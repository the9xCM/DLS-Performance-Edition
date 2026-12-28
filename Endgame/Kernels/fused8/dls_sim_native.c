#include "dls_ir_abi.h"
#include <string.h>
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wchar.h>

#define EXPORT __declspec(dllexport)
#define DISCONNECTED UINT32_C(0xffff0000)
#define SINGLE_BIT UINT32_C(0x00010001)
#define NAND_STABLE UINT32_C(0x40000000)
#define NAND_FANOUT_PROVEN UINT32_C(0x20000000)
#define NAND_PAIR_HEAD UINT32_C(0x10000000)
#define NAND_INPUT_SLOT UINT32_C(0x0fffffff)

enum { INPUTS, BUILTIN, OUTPUTS };
enum { READY_UNPLANNED, READY_EAGER, READY_REPLAY, READY_FIXED_ORDER };
enum { GROUP_SAMPLE_FRAMES = 8, SPARSE_MIN_OPERATIONS = 128, SPARSE_RETRY_TICKS = 24, DENSE_SAMPLE_TICKS = 4 };
enum { SPARSE_OFF, SPARSE_FORCED, SPARSE_ADAPTIVE };
enum { NOP = 0, NAND = 1, CLOCK = 3, TRI_STATE = 4, KEY = 5, PULSE = 6, SPLIT4 = 7, SPLIT8_4 = 8,
       SPLIT8 = 9, MERGE4 = 10, MERGE8 = 11, MERGE4_8 = 12, BUZZER = 13, BUS_COPY = 14,
       RAM8 = 15, ROM256X16 = 16, DISPLAY_RGB = 17, DISPLAY_DOT = 18 };

typedef struct { int32_t kind, chip, start, count; } scalar_operation;
typedef struct { int32_t id, parent_id, owner, ready_after; } scalar_pin;
typedef struct { int32_t frame, count, source, owner; } scalar_arrival;
typedef struct { int32_t start, length; } scalar_memory;
typedef struct {
    int32_t in_start, in_count, out_start, out_count;
    int32_t child_start, child_count, connected_inputs, is_bus;
    int32_t in_slot, in_slots, out_slot, out_slots;
} scalar_chip;
typedef struct { int32_t start, end; } scalar_group;

typedef struct {
    ir_context ir;
    scalar_operation *schedule;
    const scalar_pin *pins;
    const int32_t *gate_by_chip;
    int32_t *ready;
    scalar_arrival *arrivals;
    const uint8_t *pure;
    const uint32_t *frame_seeds;
    const int32_t *route_sources;
    int32_t schedule_count;
    int32_t chip_count;
    int32_t edge_count;
    int32_t reorder_all;
    const scalar_memory *memory;
    const int64_t *keyboard_mask;
    const scalar_chip *chips;
    int32_t *children;
    int32_t (*choose)(int32_t count);
    int64_t swaps;
    uint32_t *buzzer_notes;
    int32_t buzzer_note_count;
    int32_t *ready_final;
    int32_t *ready_counts;
    uint8_t *ready_events;
    int32_t ready_plan;
    int32_t ready_current;
    int32_t *replay_sources;
    int32_t pending_arrivals;
    int32_t pending_frame;
    uint64_t *group_watch;
    scalar_group *groups;
    uint64_t group_dirty;
    int32_t group_count;
    int32_t group_sample_frames;
    int64_t grouped_operations_avoided;
    int32_t group_sample_elided;
    const int32_t *dirty_owners;
    int32_t *watch_offsets;
    int32_t *watch_operations;
    uint64_t *schedule_dirty;
    uint64_t *schedule_required;
    int32_t sparse_state;
    int32_t sparse_policy;
    int32_t sparse_samples;
    int32_t sparse_retry;
    int32_t sparse_last_gates;
    int32_t sparse_rejected_gates;
} scalar_context;

SIZE(scalar_operation, 16);
SIZE(scalar_pin, 16);
SIZE(scalar_arrival, 16);
SIZE(scalar_memory, 8);
SIZE(scalar_chip, 48);
SIZE(scalar_group, 8);
SIZE(scalar_context, 600);
OFFSET(scalar_context, schedule, 296);
OFFSET(scalar_context, frame_seeds, 344);
OFFSET(scalar_context, schedule_count, 360);
OFFSET(scalar_context, memory, 376);
OFFSET(scalar_context, keyboard_mask, 384);
OFFSET(scalar_context, chips, 392);
OFFSET(scalar_context, children, 400);
OFFSET(scalar_context, choose, 408);
OFFSET(scalar_context, swaps, 416);
OFFSET(scalar_context, buzzer_notes, 424);
OFFSET(scalar_context, ready_final, 440);
OFFSET(scalar_context, ready_plan, 464);
OFFSET(scalar_context, replay_sources, 472);
OFFSET(scalar_context, pending_frame, 484);
OFFSET(scalar_context, group_watch, 488);
OFFSET(scalar_context, grouped_operations_avoided, 520);
OFFSET(scalar_context, group_sample_elided, 528);
OFFSET(scalar_context, dirty_owners, 536);
OFFSET(scalar_context, watch_offsets, 544);
OFFSET(scalar_context, sparse_state, 576);
OFFSET(scalar_context, buzzer_note_count, 432);

typedef int32_t (*scalar_entry)(scalar_context *);
#define DLS_ZEN3_BUILD
#include <immintrin.h>
static scalar_entry retained_step;
static scalar_entry retained_reorder;
static INIT_ONCE retained_once = INIT_ONCE_STATIC_INIT;

/* Adaptive fallback can use the qualified evaluator when the host installs a
 * different compact evaluator. Existing installations share the dense DLL. */
static BOOL CALLBACK load_retained_evaluator(PINIT_ONCE once, PVOID unused, PVOID *result)
{
    (void)once;
    (void)unused;
    (void)result;
    HMODULE self;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                            (LPCWSTR)(uintptr_t)&load_retained_evaluator, &self)) return TRUE;
    wchar_t path[MAX_PATH];
    DWORD length = GetModuleFileNameW(self, path, MAX_PATH);
    if (!length || length >= MAX_PATH) return TRUE;
    wchar_t *basename = wcsrchr(path, L'\\');
    static const wchar_t names[][sizeof(L"dls_sim_dense.dll") / sizeof(wchar_t)] = {
        L"dls_sim_prior.dll", L"dls_sim_dense.dll"
    };
    if (!basename || basename + 1 - path + (ptrdiff_t)(sizeof(names[0]) / sizeof(wchar_t)) > MAX_PATH) return TRUE;
    uint32_t retained_contract = ((uint32_t)DLS_IR_ABI_REVISION << 24) | (13u << 16) | 544u;
    for (size_t i = 0; i < sizeof(names) / sizeof(*names); i++) {
        memcpy(basename + 1, names[i], sizeof(names[i]));
        HMODULE dense = LoadLibraryExW(path, NULL, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!dense) continue;
        uint32_t (*contract)(void) = (uint32_t (*)(void))(uintptr_t)GetProcAddress(dense, "dls_scalar_contract");
        scalar_entry step = (scalar_entry)(uintptr_t)GetProcAddress(dense, "dls_scalar_step");
        scalar_entry reorder = (scalar_entry)(uintptr_t)GetProcAddress(dense, "dls_scalar_reorder");
        if (contract && step && reorder && contract() == retained_contract) {
            retained_step = step;
            retained_reorder = reorder;
            break;
        }
        FreeLibrary(dense);
    }
    return TRUE;
}

#ifdef DLS_ZEN3_BUILD
__attribute__((target("arch=x86-64")))
#endif
EXPORT uint32_t dls_scalar_contract(void)
{
#ifdef DLS_ZEN3_BUILD
    __builtin_cpu_init();
    if (!__builtin_cpu_is("znver3") || !__builtin_cpu_supports("avx2") ||
        !__builtin_cpu_supports("bmi") || !__builtin_cpu_supports("bmi2") ||
        !__builtin_cpu_supports("popcnt"))
        return 0;
#endif
    InitOnceExecuteOnce(&retained_once, load_retained_evaluator, NULL, NULL);
    return ((uint32_t)DLS_IR_ABI_REVISION << 24) | (14u << 16) | (uint32_t)sizeof(scalar_context);
}

EXPORT int32_t dls_scalar_has_retained_evaluator(void)
{
    return retained_step != NULL;
}

#pragma GCC target("arch=znver3")
static inline int random_bool(ir_context *ir)
{
    uint32_t state = ir->pcg_state * UINT32_C(747796405) + UINT32_C(2891336453);
    uint32_t word = ((state >> ((state >> 28) + 4)) ^ state) * UINT32_C(277803737);
    ir->pcg_state = state;
    ir->pcg_bool_calls++;
    return ((word >> 22) ^ word) < UINT32_C(2147483647);
}

static inline void mark_target(scalar_context *ctx, int32_t target)
{
    int32_t chip = ctx->dirty_owners[target];
    if (chip < 0) return;
    int32_t word = chip >> 6;
    ctx->ir.l0_dirty[word] |= UINT64_C(1) << (chip & 63);
    ctx->ir.l1_summary[word >> 6] |= UINT64_C(1) << (word & 63);
}

static inline int take_dirty(scalar_context *ctx, int32_t chip)
{
    int32_t word = chip >> 6;
    /* L0 holds every dirty chip. Consult it directly on event replay,
     * where most visits are hits. Maintain the dense summary on removal. */
    uint64_t *dirty = ctx->ir.l0_dirty + word;
    uint64_t bit = UINT64_C(1) << (chip & 63);
    uint64_t bits = *dirty;
    if (!(bits & bit)) return 0;
    bits &= ~bit;
    *dirty = bits;
    if (!bits) ctx->ir.l1_summary[word >> 6] &= ~(UINT64_C(1) << (word & 63));
    return 1;
}

static inline int take(scalar_context *ctx, int32_t chip)
{
    return !ctx->pure[chip] || take_dirty(ctx, chip);
}

static inline int is_builtin(int32_t kind)
{
    return kind == BUILTIN || kind < 0;
}

/* The original watch allocation holds four private integers per operation,
 * followed by the dependency lists and any lane boundaries that fit. */
static inline int64_t space_without_rows(const scalar_context *ctx)
{
    return (int64_t)ctx->ir.slot_count + 2LL * ctx->edge_count - 4LL * ctx->schedule_count;
}

static inline void invalidate_sparse_slot(scalar_context *ctx, int32_t slot)
{
    int32_t entry = ctx->watch_offsets[slot];
    if (entry >= 0) {
        /* Ordinary subscriptions are smaller than schedule_count.
         * Eligible plans use bits 0..24 for the operation and 25..30 for lane + 1. */
        if (entry >= ctx->schedule_count) {
            unsigned lane = ((unsigned)entry >> 25) - 1;
            entry &= 0x1ffffff;
            int32_t *row = ctx->watch_operations + 4LL * entry;
            row[1] |= (int32_t)(UINT32_C(1) << lane);
        }
        ctx->schedule_dirty[entry >> 6] |= UINT64_C(1) << (entry & 63);
    } else if (entry != INT32_MIN) {
        int32_t *p = ctx->watch_operations + ~entry;
        int32_t member;
        do {
            member = *p++;
            int32_t index = member & INT32_MAX;
            ctx->schedule_dirty[index >> 6] |= UINT64_C(1) << (index & 63);
        } while (member >= 0);
    }
}

static inline void carry_event(scalar_context *ctx, int32_t slot, int word, uint64_t *local)
{
    int32_t entry = ctx->watch_offsets[slot];
    if (entry >= 0) {
        /* Ordinary subscriptions are smaller than schedule_count.
         * Eligible plans use bits 0..24 for the operation and 25..30 for lane + 1. */
        if (entry >= ctx->schedule_count) {
            unsigned lane = ((unsigned)entry >> 25) - 1;
            entry &= 0x1ffffff;
            int32_t *row = ctx->watch_operations + 4LL * entry;
            row[1] |= (int32_t)(UINT32_C(1) << lane);
        }
        if ((entry >> 6)==word) *local |= UINT64_C(1)<<(entry & 63); else ctx->schedule_dirty[entry >> 6] |= UINT64_C(1) << (entry & 63);
    } else if (entry != INT32_MIN) {
        int32_t *p = ctx->watch_operations + ~entry;
        int32_t member;
        do {
            member = *p++;
            int32_t index = member & INT32_MAX;
            if ((index >> 6)==word) *local |= UINT64_C(1)<<(index & 63); else ctx->schedule_dirty[index >> 6] |= UINT64_C(1) << (index & 63);
        } while (member >= 0);
    }
}

static inline uint32_t decode_key(scalar_context *ctx, int32_t chip, uint64_t mask)
{
    ir_context *ir = &ctx->ir;
    uint16_t key = (uint16_t)ir->memory_arena[ctx->memory[chip].start];
    int bit = key >= 'A' && key <= 'Z' ? key - 'A' :
        key >= '0' && key <= '9' ? key - '0' + 26 : -1;
    return bit >= 0 &&
        ((mask >> bit) & 1u);
}

static inline uint32_t sample_key(scalar_context *ctx, int32_t chip)
{
    return decode_key(ctx, chip, __atomic_load_n(ctx->keyboard_mask, __ATOMIC_SEQ_CST));
}

#define INVALIDATE_SLOT(ctx, slot) ((ctx)->group_dirty |= (ctx)->group_watch[slot])
#include "dls_scalar_effects.inc"
#undef INVALIDATE_SLOT

#define SPARSE_EFFECTS
#define INVALIDATE_SLOT invalidate_sparse_slot
#define emit_slot emit_sparse_slot
#define propagate propagate_sparse
#define evaluate evaluate_sparse
#define replay_fused_nand replay_sparse_nand
#include "dls_scalar_effects.inc"
#undef SPARSE_EFFECTS
#undef replay_fused_nand
#undef evaluate
#undef propagate
#undef emit_slot
#undef INVALIDATE_SLOT

static int32_t choose_child(scalar_context *ctx, const int32_t *children, int32_t count)
{
    int non_bus_remaining = 0;
    for (int32_t i = 0; i < count; i++) {
        int32_t child = children[i];
        if (ctx->ready[child] == ctx->chips[child].connected_inputs) return i;
        non_bus_remaining |= !ctx->chips[child].is_bus;
    }
    int32_t selected = ctx->choose(count);
    while (non_bus_remaining && ctx->chips[children[selected]].is_bus)
        selected = (selected + 1) % count;
    return selected;
}

static int visit(scalar_context *ctx, int32_t chip, int reorder_all)
{
    const scalar_chip *parent = &ctx->chips[chip];
    propagate(ctx, parent->in_start, parent->in_count, 1, 0);
    for (int32_t i = parent->child_count - 1; i >= 0; i--) {
        int32_t *children = ctx->children + parent->child_start;
        int32_t next = children[i];
        int32_t selected = i;
        if (reorder_all)
            selected = choose_child(ctx, children, i + 1);
        else if (i > 0 && ctx->ready[next] != ctx->chips[next].connected_inputs &&
                 random_bool(&ctx->ir) && !ctx->chips[children[i - 1]].is_bus) {
            selected = i - 1;
            ctx->swaps++;
        }
        if (selected != i) {
            children[i] = children[selected];
            children[selected] = next;
            next = children[i];
        }
        if (ctx->gate_by_chip[next] < 0) {
            if (!visit(ctx, next, reorder_all)) return 0;
        } else if (take(ctx, next) && !evaluate(ctx, next, 0)) return 0;
        const scalar_chip *child = &ctx->chips[next];
        propagate(ctx, child->out_start, child->out_count, 1, 0);
        ctx->ready[next] = 0;
    }
    return 1;
}

static void append_schedule(scalar_context *ctx, int32_t chip, int32_t *length)
{
    const scalar_chip *parent = &ctx->chips[chip];
    if (parent->in_count)
        ctx->schedule[(*length)++] = (scalar_operation){ INPUTS, chip, parent->in_start, parent->in_count };
    for (int32_t i = parent->child_count - 1; i >= 0; i--) {
        int32_t next = ctx->children[parent->child_start + i];
        int kind = ctx->gate_by_chip[next] < 0 ? OUTPUTS : BUILTIN;
        if (kind == OUTPUTS) append_schedule(ctx, next, length);
        const scalar_chip *child = &ctx->chips[next];
        ctx->schedule[(*length)++] = (scalar_operation){ kind, next, child->out_start, child->out_count };
    }
}

static inline void publish_arrival(scalar_context *ctx, int32_t target, int32_t source, int32_t frame)
{
    const scalar_pin *origin = &ctx->pins[source];
    ctx->arrivals[target] = (scalar_arrival){frame, 1, origin->id, origin->parent_id};
}

static void materialize_pending_arrivals(scalar_context *ctx)
{
    if (!ctx->pending_arrivals) return;
    for (int32_t target = 0; target < ctx->ir.slot_count; target++) {
        int32_t origin = ctx->ready_counts[target];
        if (origin < 0) publish_arrival(ctx, target, ~origin, ctx->pending_frame);
    }
    ctx->pending_arrivals = 0;
}

static inline int replay_frame(scalar_context *ctx, int lazy_ready, int watch_groups);
/* The observable frame is the signed low word of elapsed ticks. Keep
 * stock signed clock division and reorder cadence without C signed overflow.
 * The ABI 13 plugins reject negative frames and the wrap step. For these
 * frames use the local ordered evaluator, including dense replay. */
static inline int legacy_frame(int32_t frame)
{
    return (uint32_t)frame < (uint32_t)INT32_MAX;
}

static inline void advance_frame(ir_context *ir)
{
    ir->simulation_frame = ir->simulation_frame == INT32_MAX ? INT32_MIN : ir->simulation_frame + 1;
}

static inline int valid_span(int32_t frame, int32_t count)
{
    return count == 1 || frame <= INT32_MAX - count;
}

static inline int ordinary_span(int32_t frame)
{
    int phase = frame % 100;
    return phase < 0 ? -phase : phase ? 100 - phase : 1;
}

static int replay_sparse_frame(scalar_context *ctx);

static inline void record_dense_sample(scalar_context *ctx, int64_t previous_evaluations, int32_t frames)
{
    int64_t evaluations = ctx->ir.gate_evaluations - previous_evaluations;
    ctx->sparse_last_gates = (int32_t)(frames == 1 ? evaluations : evaluations / frames);
    if (ctx->sparse_last_gates * INT64_C(8) > ctx->schedule_count) ctx->sparse_samples = 0;
    else if (ctx->sparse_samples < 2) ctx->sparse_samples += frames;
}

static inline int use_sparse(scalar_context *ctx)
{
    if (ctx->sparse_policy == SPARSE_FORCED) return 1;
    if (ctx->sparse_state == 2) return 1;
    if (ctx->sparse_retry > 0) {
        ctx->sparse_retry--;
        if (ctx->sparse_last_gates * INT64_C(2) >= ctx->sparse_rejected_gates) return 0;
    }
    /* A single low tick can be part of a dense waveform. Require sustained
     * evidence before paying to arm every operation and probe the worklist. */
    if (ctx->sparse_samples < 2) return 0;
    ctx->sparse_samples = 0;
    ctx->sparse_retry = 0;
    return 1;
}

static inline int can_use_sparse(const scalar_context *ctx)
{
    return ctx->watch_offsets &&
        (ctx->sparse_policy == SPARSE_FORCED || ctx->schedule_count >= SPARSE_MIN_OPERATIONS);
}

static inline void invalidate_sparse_after_visit(scalar_context *ctx)
{
    if (ctx->sparse_state == 2) ctx->sparse_samples = 0;
    if (ctx->ready_plan == READY_UNPLANNED) {
        ctx->sparse_state = 0;
        ctx->sparse_retry = 0;
        ctx->sparse_samples = 0;
    } else if (ctx->sparse_state) ctx->sparse_state = 1;
}

EXPORT int32_t dls_scalar_reorder(scalar_context *ctx)
{
    int sparse = can_use_sparse(ctx);
    if (retained_reorder && !sparse && legacy_frame(ctx->ir.simulation_frame)) return retained_reorder(ctx);
    ir_context *ir = &ctx->ir;
    if (ir->max_steps != 1 ||
        (!ctx->reorder_all && ir->simulation_frame % 100 != 0) || ctx->chip_count < 1)
        return 0;
    int fixed_order = !ctx->reorder_all && ctx->ready_plan == READY_FIXED_ORDER && ctx->ready_current;
    if (fixed_order && sparse && use_sparse(ctx)) {
        ir->pcg_state = ctx->frame_seeds[0];
        advance_frame(ir);
        int complete = replay_sparse_frame(ctx);
        ir->real_steps = ir->steps_done = complete;
        return complete ? 1 : -1;
    }
    if (retained_reorder && legacy_frame(ir->simulation_frame)) {
        int64_t before = ir->gate_evaluations;
        int result = retained_reorder(ctx);
        if (!fixed_order) invalidate_sparse_after_visit(ctx);
        if (result > 0) record_dense_sample(ctx, before, 1);
        return result;
    }
    if (fixed_order) {
        ir->pcg_state = ctx->frame_seeds[0];
        advance_frame(ir);
        int watch_groups = ctx->group_count != 0 && ctx->group_sample_frames >= 0;
        int64_t before = ir->gate_evaluations;
        for (int32_t input = 0; input < ir->root_input_count; input++)
            emit_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], watch_groups);
        int complete = replay_frame(ctx, 1, watch_groups);
        if (sparse && complete) record_dense_sample(ctx, before, 1);
        /* Keep watches maintained by replay. If sampling had disabled
         * them, invalidate the old masks before enabling them again. */
        if (!watch_groups) ctx->group_dirty = UINT64_MAX;
        ctx->group_sample_frames = ctx->group_sample_elided = 0;
        ir->real_steps = ir->steps_done = complete;
        return complete ? 1 : -1;
    }
    materialize_pending_arrivals(ctx);
    ir->pcg_state = ctx->frame_seeds[0];
    advance_frame(ir);
    for (int32_t input = 0; input < ir->root_input_count; input++)
        ir->slots[ir->root_input_slots[input]] = ir->root_input_shadow[input];

    int64_t before = ir->gate_evaluations;
    int complete = visit(ctx, 0, ctx->reorder_all);
    if (ctx->reorder_all || ctx->swaps != 0) {
        ctx->schedule_count = 0;
        append_schedule(ctx, 0, &ctx->schedule_count);
        ctx->ready_plan = READY_UNPLANNED;
    }
    invalidate_sparse_after_visit(ctx);
    if (sparse && complete) record_dense_sample(ctx, before, 1);
    ctx->ready_current = complete;
    ctx->group_dirty = UINT64_MAX;
    ctx->group_sample_frames = ctx->group_sample_elided = 0;
    ir->real_steps = ir->steps_done = complete;
    return complete ? 1 : -1;
}

/* A clean group can elide only deliveries with derived metadata and pure gates.
 * Any ordinary-frame change to a watched slot invalidates its groups. */
static int group_eligible(const scalar_context *ctx, scalar_operation op)
{
    if (is_builtin(op.kind) && !ctx->pure[op.chip]) return 0;
    for (int32_t edge = op.start; edge < op.start + op.count; edge++)
        if (ctx->replay_sources[edge] >= 0) return 0;
    return 1;
}

static void plan_groups(scalar_context *ctx)
{
    if (ctx->ir.slot_count != 0)
        memset(ctx->group_watch, 0, (size_t)ctx->ir.slot_count * sizeof(*ctx->group_watch));
    ctx->group_dirty = UINT64_MAX;
    /* Scale the cap with the amount of schedule represented by each bit.
     * Restrict the cap so a single changed slot cannot wake an arbitrarily long span. */
    int32_t max_span = 1 + (ctx->schedule_count - 1) / 64;
    if (max_span < 128) max_span = 128;
    if (max_span > 512) max_span = 512;
    int32_t start = 0;
    while (start < ctx->schedule_count && ctx->group_count < 64) {
        int32_t end = start;
        while (end < ctx->schedule_count && end - start < max_span && group_eligible(ctx, ctx->schedule[end])) end++;
        if (end - start >= 24) {
            uint64_t bit = UINT64_C(1) << ctx->group_count;
            ctx->groups[ctx->group_count++] = (scalar_group){start, end};
            for (int32_t i = start; i < end; i++) {
                scalar_operation op = ctx->schedule[i];
                for (int32_t edge = op.start; edge < op.start + op.count; edge++) {
                    ctx->group_watch[ctx->route_sources[edge]] |= bit;
                    ctx->group_watch[ctx->ir.aux_slots[edge]] |= bit;
                }
                if (is_builtin(op.kind)) {
                    const scalar_chip *chip = &ctx->chips[op.chip];
                    for (int32_t pin = 0; pin < chip->in_slots; pin++) ctx->group_watch[chip->in_slot + pin] |= bit;
                    for (int32_t pin = 0; pin < chip->out_slots; pin++) ctx->group_watch[chip->out_slot + pin] |= bit;
                }
            }
        }
        start = end > start ? end : start + 1;
    }
}

static int has_non_delivery_writer(const scalar_context *ctx, int32_t target)
{
    const scalar_chip *root = &ctx->chips[0];
    if (target >= root->in_slot && target - root->in_slot < root->in_slots) return 1;
    int32_t owner = ctx->pins[target].owner;
    const scalar_chip *chip = &ctx->chips[owner];
    return ctx->gate_by_chip[owner] >= 0 && target >= chip->out_slot && target - chip->out_slot < chip->out_slots;
}

/* A negative tag stores the NAND input slot. Stable fanout additionally
 * requires a sole writer for the output and for each destination. */
static void plan_fused_nands(scalar_context *ctx)
{
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        scalar_operation *op = &ctx->schedule[i];
        if (!is_builtin(op->kind) || !ctx->pure[op->chip]) continue;
        op->kind = BUILTIN;
        const gate_hot *gate = &ctx->ir.gates[ctx->gate_by_chip[op->chip]];
        if (gate->op != NAND || gate->in0 != gate->out0 - 2 || (uint32_t)gate->in0 > NAND_INPUT_SLOT) continue;
        int stable = op->count != 0 && ctx->ready_counts[gate->out0] == 0;
        int32_t edge = op->start, end = edge + op->count;
        for (; edge < end && ctx->replay_sources[edge] == ~gate->out0; edge++) {
            if (stable && has_non_delivery_writer(ctx, ctx->ir.aux_slots[edge])) stable = 0;
        }
        if (edge == end) op->kind = INT32_MIN + gate->in0 + (stable ? (int32_t)NAND_STABLE : 0);
    }
}

/* Keep each pair in one replay span. Both operations still occupy their
 * original schedule indices for eager replay and fault-prefix restoration. */
static void plan_nand_pairs(scalar_context *ctx)
{
    if (ctx->group_count == 0) return;
    int32_t group = 0;
    int32_t end = 0;
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        if (i == end) {
            if (group == ctx->group_count) end = ctx->schedule_count;
            else if (i < ctx->groups[group].start) end = ctx->groups[group].start;
            else end = ctx->groups[group++].end;
        }
        if (i + 1 >= end) continue;
        scalar_operation *first = &ctx->schedule[i];
        const scalar_operation *second = first + 1;
        if (first->kind >= 0 || second->kind >= 0
            || ((uint32_t)first->kind & (uint32_t)second->kind & NAND_STABLE) == 0
            || (first->chip >> 6) != (second->chip >> 6))
            continue;
        first->kind += (int32_t)NAND_PAIR_HEAD;
        i++;
    }
}

static void count_ready_events(scalar_context *ctx, int32_t start, int32_t count)
{
    for (int32_t edge = start, end = start + count; edge < end; edge++)
        if (ctx->ready_events[edge]) ctx->ready_final[ctx->pins[ctx->ir.aux_slots[edge]].owner]++;
}

/* Start from the derived end-of-frame readiness. A completed dry visit
 * restores that vector because every modified owner resets in this order.
 * Check before descent, exactly where periodic visit can draw from PCG. */
static int periodic_order_fixed(scalar_context *ctx, int32_t chip)
{
    const scalar_chip *parent = &ctx->chips[chip];
    int fixed = 1;
    count_ready_events(ctx, parent->in_start, parent->in_count);
    for (int32_t i = parent->child_count - 1; i >= 0; i--) {
        int32_t next = ctx->children[parent->child_start + i];
        const scalar_chip *child = &ctx->chips[next];
        if (i > 0 && ctx->ready_final[next] != child->connected_inputs) fixed = 0;
        if (ctx->gate_by_chip[next] < 0) fixed &= periodic_order_fixed(ctx, next);
        count_ready_events(ctx, child->out_start, child->out_count);
        ctx->ready_final[next] = 0;
    }
    return fixed;
}
/* On an ordinary frame, the fixed schedule makes readiness independent of signals.
 * Keep eager handling if a non-reset owner can accumulate readiness across frames. */
static void plan_readiness(scalar_context *ctx)
{
    ctx->ready_plan = READY_EAGER;
    ctx->group_count = 0;
    for (int32_t chip = 0; chip < ctx->chip_count; chip++) ctx->ready_final[chip] = -1;
    if (ctx->edge_count != 0) memset(ctx->ready_events, 0, (size_t)ctx->edge_count);
    if (ctx->ir.slot_count != 0)
        memset(ctx->ready_counts, 0, (size_t)ctx->ir.slot_count * sizeof(*ctx->ready_counts));
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        scalar_operation op = ctx->schedule[i];
        if (op.kind != INPUTS) ctx->ready_final[op.chip] = 0;
    }
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        scalar_operation op = ctx->schedule[i];
        for (int32_t edge = op.start; edge < op.start + op.count; edge++) {
            int32_t target = ctx->ir.aux_slots[edge];
            scalar_pin pin = ctx->pins[target];
            int32_t received = ++ctx->ready_counts[target];
            if (pin.ready_after <= 0 || received != pin.ready_after) continue;
            if (ctx->ready_final[pin.owner] < 0) return;
            ctx->ready_events[edge] = 1;
            ctx->ready_final[pin.owner]++;
        }
        if (op.kind != INPUTS) ctx->ready_final[op.chip] = 0;
    }
    /* Each actual schedule edge is delivered once. Targets with exactly one
     * scheduled arrival have frame, count and identity derived from that edge. */
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        scalar_operation op = ctx->schedule[i];
        for (int32_t edge = op.start; edge < op.start + op.count; edge++) {
            int32_t target = ctx->ir.aux_slots[edge], source = ctx->route_sources[edge];
            if (ctx->ready_counts[target] == 1) {
                source = ~source;
                /* Counts are scratch after planning. Complemented indices mark
                 * the targets whose metadata must be materialized. */
                ctx->ready_counts[target] = source;
            }
            ctx->replay_sources[edge] = source;
        }
    }
    ctx->ready_plan = periodic_order_fixed(ctx, 0) ? READY_FIXED_ORDER : READY_REPLAY;
    plan_groups(ctx);
    plan_fused_nands(ctx);
    plan_nand_pairs(ctx);
}

static void restore_ready_prefix(scalar_context *ctx, int32_t completed)
{
    materialize_pending_arrivals(ctx);
    for (int32_t i = 0; i < completed; i++) {
        scalar_operation op = ctx->schedule[i];
        for (int32_t edge = op.start; edge < op.start + op.count; edge++) {
            int32_t target = ctx->ir.aux_slots[edge];
            if (ctx->ready_events[edge]) ctx->ready[ctx->pins[target].owner]++;
            int32_t source = ctx->replay_sources[edge];
            if (source < 0) publish_arrival(ctx, target, ~source, ctx->ir.simulation_frame);
        }
        if (op.kind != INPUTS) ctx->ready[op.chip] = 0;
    }
    ctx->ready_current = 0;
    ctx->group_dirty = UINT64_MAX;
    ctx->group_sample_frames = ctx->group_sample_elided = 0;
}

static inline int32_t replay_span(scalar_context *ctx, int32_t start, int32_t end, int lazy_ready, int watch_groups)
{
    for (int32_t i = start; i < end; i++) {
        scalar_operation op = ctx->schedule[i];
        if (lazy_ready && op.kind < 0) {
            if (watch_groups && ((uint32_t)op.kind & NAND_PAIR_HEAD) != 0 && i + 1 < end) {
                scalar_operation second = ctx->schedule[i + 1];
                uint32_t proven = (uint32_t)op.kind & (uint32_t)second.kind & NAND_FANOUT_PROVEN;
                uint64_t dirty = (UINT64_C(1) << (op.chip & 63)) | (UINT64_C(1) << (second.chip & 63));
                /* A proven clean first NAND performs no writes and therefore
                 * cannot dirty the second NAND, even if their pins connect. */
                if (!proven || (ctx->ir.l0_dirty[op.chip >> 6] & dirty) != 0) {
                    replay_fused_nand(ctx, op, &ctx->schedule[i].kind, watch_groups);
                    replay_fused_nand(ctx, second, &ctx->schedule[i + 1].kind, watch_groups);
                }
                i++;
                continue;
            }
            replay_fused_nand(ctx, op, &ctx->schedule[i].kind, watch_groups);
            continue;
        }
        if (is_builtin(op.kind) && take(ctx, op.chip) && !evaluate(ctx, op.chip, watch_groups)) return i;
        propagate(ctx, op.start, op.count, !lazy_ready, watch_groups);
        if (!lazy_ready && op.kind != INPUTS) ctx->ready[op.chip] = 0;
    }
    return -1;
}

static inline int replay_frame(scalar_context *ctx, int lazy_ready, int watch_groups)
{
    int32_t failed;
    if (watch_groups) {
        int32_t next = 0;
        for (int32_t i = 0; i < ctx->group_count; i++) {
            scalar_group group = ctx->groups[i];
            failed = replay_span(ctx, next, group.start, 1, 1);
            if (failed >= 0) goto fault;
            uint64_t bit = UINT64_C(1) << i;
            if (ctx->group_dirty & bit) {
                /* Changes during this execution mark the span for another pass. */
                ctx->group_dirty &= ~bit;
                failed = replay_span(ctx, group.start, group.end, 1, 1);
                if (failed >= 0) goto fault;
            } else {
                ctx->grouped_operations_avoided += group.end - group.start;
            }
            next = group.end;
        }
        failed = replay_span(ctx, next, ctx->schedule_count, 1, 1);
    } else {
        failed = replay_span(ctx, 0, ctx->schedule_count, lazy_ready, 0);
    }
    if (failed >= 0) goto fault;
    if (lazy_ready && !ctx->ready_current) {
        for (int32_t chip = 0; chip < ctx->chip_count; chip++)
            if (ctx->ready_final[chip] >= 0) ctx->ready[chip] = ctx->ready_final[chip];
        ctx->ready_current = 1;
    }
    if (lazy_ready) {
        ctx->pending_arrivals = 1;
        ctx->pending_frame = ctx->ir.simulation_frame;
    }
    return 1;

fault:
    if (lazy_ready) restore_ready_prefix(ctx, failed);
    return 0;
}

static void record_sparse_watch(scalar_context *ctx, int32_t slot, int32_t operation, int fill)
{
    int32_t *offset = &ctx->watch_offsets[slot + 1];
    if (fill) ctx->watch_operations[--*offset] = operation;
    else ++*offset;
}

static void record_operation_watches(scalar_context *ctx, int32_t index, int fill)
{
    scalar_operation op = ctx->schedule[index];
    /* A sole-writer output is produced before this operation's own
     * fanout. Its changes cannot require replay of that same operation.
     * Preserve subscriptions for external writers and every other reader. */
    const scalar_chip *owner = &ctx->chips[op.chip];
    int builtin = is_builtin(op.kind);
    int32_t previous_source = -1;
    for (int32_t edge = op.start, end = op.start + op.count; edge < end; edge++) {
        int32_t source = ctx->route_sources[edge];
        int32_t target = ctx->ir.aux_slots[edge];
        if (source != previous_source && !(builtin && source >= owner->out_slot &&
            source - owner->out_slot < owner->out_slots && ctx->ready_counts[source] == 0))
            record_sparse_watch(ctx, source, index, fill);
        previous_source = source;
        /* This delivery already establishes equality when it is the sole
         * writer. Readers subscribe separately to this destination. */
        if (has_non_delivery_writer(ctx, target)) record_sparse_watch(ctx, target, index, fill);
    }
    if (is_builtin(op.kind)) {
        const scalar_chip *chip = &ctx->chips[op.chip];
        for (int32_t i = chip->in_slot; i < chip->in_slot + chip->in_slots; i++)
            record_sparse_watch(ctx, i, index, fill);
        for (int32_t i = chip->out_slot; i < chip->out_slot + chip->out_slots; i++)
            if (ctx->ready_counts[i] != 0) record_sparse_watch(ctx, i, index, fill);
    }
}

/* A nested memory can be changed only by its own evaluator. Root
 * children also allow out-of-band internal-state edits, so keep polling
 * those. Never suppress a delivery that participates in contention. */
static int watchable_operation(const scalar_context *ctx, scalar_operation op)
{
    if (op.kind != BUILTIN || ctx->pure[op.chip]) return group_eligible(ctx, op);
    int op_code = ctx->ir.gates[ctx->gate_by_chip[op.chip]].op;
    if (op_code != NOP) {
        if (op_code != RAM8 && op_code != ROM256X16 && op_code != PULSE) return 0;
        int32_t bit = op.chip - 1;
        if (bit < 0 || bit >= ctx->schedule_count ||
            (ctx->schedule_dirty[bit >> 6] & (UINT64_C(1) << (bit & 63)))) return 0;
    }
    for (int32_t edge = op.start; edge < op.start + op.count; edge++)
        if (ctx->replay_sources[edge] >= 0) return 0;
    return 1;
}

/* Compile only one-way delivery regions. All source notifications
 * must belong to this operation. No destination may be a source here,
 * have a competing driver or depend on arrival order. External cycles
 * remain scheduled through the original ordered bitmap. */
static int32_t compile_lanes(scalar_context *ctx, int32_t i, scalar_operation op,
                             int32_t *row, int32_t cursor, int64_t limit)
{
    if (op.count < 12 || (op.kind != INPUTS && op.kind != OUTPUTS) ||
        ctx->schedule_count > 0x2000000 || limit - cursor < 33 ||
        (ctx->schedule_required[i >> 6] & (UINT64_C(1) << (i & 63)))) return cursor;
    int32_t end = op.start + op.count;
    int32_t *bounds = ctx->watch_operations + cursor;
    /* At most 32 groups. Never split a run from one source. */
    int32_t width = 1 + (op.count - 1) / 32;
    int32_t first = op.start, lanes = 1;
    bounds[0] = first;
    for (int32_t e = first; e < end; e++) {
        int32_t src = ctx->route_sources[e], dst = ctx->ir.aux_slots[e];
        int32_t sub = ctx->watch_offsets[dst];
        if (ctx->replay_sources[e] != ~src || ctx->watch_offsets[src] != i ||
            sub == i || (sub < 0 && sub != INT32_MIN) ||
            has_non_delivery_writer(ctx, dst)) return cursor;
        if (e - first >= width && ctx->route_sources[e - 1] != src) {
            first = e;
            bounds[lanes++] = e;
        }
    }
    if (lanes < 2) return cursor;
    bounds[lanes] = end;
    /* A repeated source may not straddle two groups. Temporarily
     * annotate the entries and undo the prefix on conflict. */
    for (int lane = 0; lane < lanes; lane++) {
        int32_t code = ((lane + 1) << 25) | i;
        for (int32_t e = bounds[lane]; e < bounds[lane + 1]; e++) {
            int32_t *sub = ctx->watch_offsets + ctx->route_sources[e];
            if (*sub != i && *sub != code) {
                for (int32_t p = op.start; p < e; p++)
                    ctx->watch_offsets[ctx->route_sources[p]] = i;
                return cursor;
            }
            *sub = code;
        }
    }
    /* -1 remains general. Nonnegative rows belong to RAM. */
    row[0] = 3;
    row[1] = 0;
    row[2] = cursor;
    return cursor + lanes + 1;
}

static inline void deliver_lanes(scalar_context *ctx, const int32_t *bounds, uint32_t pending)
{
    uint32_t *slots = ctx->ir.slots;
    while (pending) {
        int lane = __builtin_ctz(pending);
        pending &= pending - 1;
        for (int32_t e = bounds[lane], end = bounds[lane + 1]; e < end; e++) {
            int32_t dst = ctx->ir.aux_slots[e];
            uint32_t value = slots[ctx->route_sources[e]];
            if (value != slots[dst]) {
                slots[dst] = value;
                mark_target(ctx, dst);
                invalidate_sparse_slot(ctx, dst);
            }
        }
    }
}

static void plan_sparse(scalar_context *ctx, size_t word_count)
{
    size_t slots = (size_t)ctx->ir.slot_count;
    memset(ctx->watch_offsets, 0, (slots + 1) * sizeof(*ctx->watch_offsets));
    /* Borrow the unarmed dirty bitmap for root membership during planning.
     * The first replay overwrites it with every operation armed. */
    memset(ctx->schedule_dirty, 0, word_count * sizeof(*ctx->schedule_dirty));
    const scalar_chip *root = ctx->chips;
    for (int32_t i = 0; i < root->child_count; i++) {
        int32_t bit = ctx->children[root->child_start + i] - 1;
        if (bit >= 0 && bit < ctx->schedule_count)
            ctx->schedule_dirty[bit >> 6] |= UINT64_C(1) << (bit & 63);
    }
    memset(ctx->schedule_required, 0, word_count * sizeof(*ctx->schedule_required));
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        if (watchable_operation(ctx, ctx->schedule[i])) record_operation_watches(ctx, i, 0);
        else ctx->schedule_required[i >> 6] |= UINT64_C(1) << (i & 63);
    }
    for (size_t slot = 1; slot <= slots; slot++) ctx->watch_offsets[slot] += ctx->watch_offsets[slot - 1];
    int32_t total = ctx->watch_offsets[slots];
    for (int32_t i = ctx->schedule_count; i > 0; ) {
        --i;
        if (!(ctx->schedule_required[i >> 6] & (UINT64_C(1) << (i & 63)))) record_operation_watches(ctx, i, 1);
    }
    memmove(ctx->watch_offsets, ctx->watch_offsets + 1, slots * sizeof(*ctx->watch_offsets));
    ctx->watch_offsets[slots] = total;
    int32_t output = 0;
    for (size_t slot = 0; slot < slots; slot++) {
        int32_t begin = ctx->watch_offsets[slot];
        ctx->watch_offsets[slot] = output;
        int32_t previous = -1;
        for (int32_t i = begin, end = ctx->watch_offsets[slot + 1]; i < end; i++) {
            int32_t index = ctx->watch_operations[i];
            if (index != previous) ctx->watch_operations[output++] = index;
            previous = index;
        }
    }
    ctx->watch_offsets[slots] = output;
    int64_t tail = space_without_rows(ctx);
    /* Reserve the fixed-stride dispatch table only when it fits.
     * A replan always rebuilds the lists at their original base. */
    int32_t shift = tail >= output ? ctx->schedule_count * 4 : 0;
    if (shift) memmove(ctx->watch_operations + shift, ctx->watch_operations,
                       (size_t)output * sizeof(int32_t));
    /* Compile each slot to an immediate operation number, an empty
     * sentinel or a complemented list offset. Flag the final operation
     * of each shared list. Two members ensure the largest valid start
     * cannot collide with INT32_MIN. The dense ABI sees none of this. */
    for (size_t slot = 0; slot < slots; slot++) {
        int32_t begin = shift + ctx->watch_offsets[slot], end = shift + ctx->watch_offsets[slot + 1];
        if (begin == end) ctx->watch_offsets[slot] = INT32_MIN;
        else if (end == begin + 1) ctx->watch_offsets[slot] = ctx->watch_operations[begin];
        else {
            ctx->watch_offsets[slot] = ~begin;
            ctx->watch_operations[end - 1] |= INT32_MIN;
        }
    }
    /* Compile eligible byte memories separately from the shared
     * schedule. No extra allocation, no new tags in dense replay. */
    /* Capacity equals pins + twice the edge count. After compaction
     * the offsets sentinel is free for plan flags (2 = RAM rows,
     * 1 = all proved keys low on the previous armed replay). */
    ctx->watch_offsets[slots] = tail >= output ? 2 : 0;
    if (tail >= output) {
        int32_t *plan = ctx->watch_operations;
        output += shift;
        for (int32_t i = 0; i < ctx->schedule_count; i++) {
            scalar_operation op = ctx->schedule[i];
            int32_t *row = plan + 4LL * i;
            memcpy(row, &op, sizeof(op));
            output = compile_lanes(ctx, i, op, row, output, tail + shift);
            if (op.kind != BUILTIN || ctx->pure[op.chip]) continue;
            gate_hot g = ctx->ir.gates[ctx->gate_by_chip[op.chip]];
            if (g.op != RAM8 || ctx->ready_counts[g.out0]) continue;
            int32_t e = op.start;
            for (; e < op.start + op.count; e++)
                if (ctx->replay_sources[e] != ~g.out0 ||
                    has_non_delivery_writer(ctx, ctx->ir.aux_slots[e])) break;
            if (e == op.start + op.count) {
                row[0] = 4;
                row[1] = g.in0;
                row[2] = g.out0;
                row[3] = ctx->memory[op.chip].start;
            }
        }
    }
}

/* Required operations have no watch entries. While armed, a clear
 * dirty bit on a required operation encodes a proved KEY fanout.
 * First replay after planning, dense execution or faults arms all bits. */
static int stable_key(const scalar_context *ctx, scalar_operation op)
{
    if (op.kind != BUILTIN) return 0;
    const gate_hot *gate = &ctx->ir.gates[ctx->gate_by_chip[op.chip]];
    if (gate->op != KEY || ctx->ready_counts[gate->out0] != 0) return 0;
    for (int32_t e = op.start; e < op.start + op.count; e++)
        if (ctx->replay_sources[e] != ~gate->out0 || has_non_delivery_writer(ctx, ctx->ir.aux_slots[e])) return 0;
    return 1;
}

static inline void carry_nand(scalar_context *ctx, scalar_operation op, int32_t *kind, int word, uint64_t *local)
{
    ir_context *ir = &ctx->ir;
    uint32_t *slots = ir->slots;
    uint32_t tag = (uint32_t)op.kind;
    int32_t in = (int32_t)(tag & NAND_INPUT_SLOT), out = in + 2;
    int proven = (tag & NAND_FANOUT_PROVEN) != 0;
    uint32_t value;
    if (take_dirty(ctx, op.chip)) {
        value = 1u ^ ((slots[in] & slots[in + 1]) & 1u);
        ir->gate_evaluations++;
        if (proven && value == slots[out]) return;
        if (slots[out] != value) {
            slots[out] = value;
            carry_event(ctx,out,word,local);
        }
    } else {
        if (proven) return;
        value = slots[out];
    }
    for (int32_t edge = op.start, end = edge + op.count; edge < end; edge++) {
        int32_t target = ir->aux_slots[edge];
        if (value != slots[target]) {
            slots[target] = value;
            mark_target(ctx, target);
            carry_event(ctx,target,word,local);
        }
    }
    /* Only an executed delivery can establish equality after compilation. */
    if (!proven && (tag & NAND_STABLE) != 0) *kind = op.kind + (int32_t)NAND_FANOUT_PROVEN;
}

static int replay_sparse_frame(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    int64_t before = ir->gate_evaluations;
    int previously_armed = ctx->sparse_state == 2;
    size_t word_count = ((size_t)ctx->schedule_count + 63) / 64;
    if (ctx->sparse_state == 0) plan_sparse(ctx, word_count);
    if (ctx->sparse_state < 2 && word_count != 0) {
        memset(ctx->schedule_dirty, 0xff, word_count * sizeof(*ctx->schedule_dirty));
        unsigned tail = (unsigned)ctx->schedule_count & 63;
        if (tail) ctx->schedule_dirty[word_count - 1] = (UINT64_C(1) << tail) - 1;
        ctx->sparse_state = 2;
    }
    for (int32_t input = 0; input < ir->root_input_count; input++)
        emit_sparse_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], 1);

    /* A clear mandatory bit identifies a sole-writer KEY whose fanout
     * is current. Establish zero outputs by observing an entire armed
     * replay. The proof lasts only while the sparse plan remains armed. */
    int low = previously_armed && (ctx->watch_offsets[ir->slot_count] & 1);
    int32_t *plan = previously_armed && (ctx->watch_offsets[ir->slot_count] & 2)
        ? ctx->watch_operations : NULL;
    const unsigned char *program = plan ? (const unsigned char *)plan :
                                           (const unsigned char *)ctx->schedule;
    int next_low = previously_armed;
    int32_t visited = 0;
    for (size_t word = 0; word < word_count; word++) {
        /* One branch per 1024-bit span until a cache line has any
         * work. No packing. Re-test once a delivery may have fired. */
        if (!(ctx->schedule_dirty[word] | ctx->schedule_required[word])) {
            for (; word_count-word >= 16; word+=16) {
                const __m256i *d=(const __m256i*)(ctx->schedule_dirty+word);
                const __m256i *r=(const __m256i*)(ctx->schedule_required+word);
#define TAKE8(i) _mm256_or_si256(_mm256_loadu_si256(d+i),_mm256_loadu_si256(r+i))
                __m256i a=TAKE8(0),b=TAKE8(1);
                __m256i ab=_mm256_or_si256(a,b);
                if (!_mm256_testz_si256(ab,ab)) break;
                __m256i cd=_mm256_or_si256(TAKE8(2),TAKE8(3));
#undef TAKE8
                if (!_mm256_testz_si256(cd,cd)) {word+=8; break;}
            }
            if (word==word_count) break;
        }
        uint64_t *dirty = &ctx->schedule_dirty[word];
        uint64_t required = ctx->schedule_required[word];
        uint64_t rest = UINT64_MAX;
        uint64_t due;
        while ((due = (*dirty | required) & rest) != 0) {
            unsigned bit_index = (unsigned)__builtin_ctzll(due);
            uint64_t bit = UINT64_C(1) << bit_index;
            int32_t index = (int32_t)(word * 64 + bit_index);
            /* Writes to operations at or before this index remain armed for
             * next tick. Later writes are visible on the next selection. */
            rest = ~(bit | (bit - 1));
            if (!(*dirty & bit)) {
                /* Consume an ordered prefix of stable keys. An empty mask
                 * proves zero for any binding. Preserve each atomic read,
                 * and decode the very first nonempty sample exactly once. */
                uint64_t mask = __atomic_load_n(ctx->keyboard_mask, __ATOMIC_SEQ_CST);
                if (low && !mask) {
                    int consumed = 1;
                    uint64_t keys = required & ~*dirty & rest;
                    uint64_t stop = *dirty & rest;
                    keys &= stop ? (stop & (0 - stop)) - 1 : UINT64_MAX;
                    while (keys) {
                        mask = __atomic_load_n(ctx->keyboard_mask, __ATOMIC_SEQ_CST);
                        if (mask) break;
                        keys &= keys - 1;
                        consumed++;
                    }
                    visited += consumed;
                    ir->gate_evaluations += consumed;
                    if (!keys) {
                        if (!stop) break;
                        rest = stop | (0 - stop);
                        continue;
                    }
                    index = (int32_t)(word * 64 + __builtin_ctzll(keys));
                    rest = ~((keys - 1) ^ keys);
                }
                scalar_operation key = ctx->schedule[index];
                int32_t out = ir->gates[ctx->gate_by_chip[key.chip]].out0;
                uint32_t value = decode_key(ctx, key.chip, mask);
                if (value) next_low = 0;
                ir->gate_evaluations++;
                if (value != ir->slots[out]) {
                    emit_sparse_slot(ctx, out, value, 1);
                    propagate_sparse(ctx, key.start, key.count, 0, 1);
                }
                visited++;
                continue;
            }
            scalar_operation op;
            memcpy(&op,program+(size_t)index*sizeof(op),sizeof(op));
            if (!(required & bit) || (!previously_armed && stable_key(ctx, op))) *dirty &= ~bit;
            if (op.kind < 0) {
                uint64_t local=*dirty;
                while (1) {
                    carry_nand(ctx,op,&ctx->schedule[index].kind,(int)word,&local);
                    uint64_t active=(local|required)&rest;
                    if (!active) break;
                    unsigned off=__builtin_ctzll(active);
                    uint64_t mask=UINT64_C(1)<<off;
                    if (required&mask) break;
                    index=(int32_t)(word*64+off);
                    memcpy(&op,program+(size_t)index*sizeof(op),sizeof(op));
                    if (op.kind>=0) break;
                    local&=~mask;
                    rest=~(mask|(mask-1));
                    visited++;
                }
                *dirty=local;
            } else {
                /* Only after a complete arming tick. Addresses 256 and
                 * above retain alias, clear-before-fault and prefix logic. */
                if (op.kind == 3) {
                    /* The full arming replay established equality.
                     * Retain notifications arriving after this visit for
                     * the next tick, including feedback via other chips. */
                    uint32_t pending = (uint32_t)op.chip;
                    plan[4LL*index+1] = 0;
                    deliver_lanes(ctx, ctx->watch_operations + op.start, pending);
                    visited++;
                    continue;
                }
                if (op.kind == 4) {
                    if ((uint16_t)ir->slots[op.chip] >= 256) {
                        op = ctx->schedule[index];
                        goto generic8;
                    }
                    const uint32_t *in = ir->slots + op.chip;
                    uint32_t *mem = ir->memory_arena + op.count;
                    uint32_t address = (uint16_t)in[0];
                    uint32_t high = in[4] & 1u;
                    ir->gate_evaluations++;
                    if (high && !mem[256]) {
                        if (in[3] & 1u) memset(mem, 0, 256 * sizeof(*mem));
                        else if (in[2] & 1u) mem[address] = (uint16_t)in[1];
                    }
                    mem[256] = high;
                    uint32_t value = (uint16_t)mem[address];
                    if (ir->slots[op.start] == value) {
                        visited++;
                        continue;
                    }
                    emit_sparse_slot(ctx, op.start, value, 1);
                    op = ctx->schedule[index];
                } else {
generic8:
                    if (op.kind == BUILTIN && take(ctx, op.chip) && !evaluate_sparse(ctx, op.chip, 1)) {
                    ctx->grouped_operations_avoided += index - visited;
                    restore_ready_prefix(ctx, index);
                    ctx->sparse_state = 1;
                    ctx->sparse_samples = 0;
                    return 0;
                    }
                }
                propagate_sparse(ctx, op.start, op.count, 0, 1);
            }
            visited++;
        }
    }
    if (!previously_armed && (ctx->watch_offsets[ir->slot_count] & 2))
        for(int32_t i=0;i<ctx->schedule_count;i++)
            if(ctx->schedule[i].kind<0) ctx->watch_operations[4LL*i]=ctx->schedule[i].kind;
    ctx->watch_offsets[ir->slot_count] = (ctx->watch_offsets[ir->slot_count] & 2) | next_low;
    ctx->grouped_operations_avoided += ctx->schedule_count - visited;
    if (ctx->sparse_policy == SPARSE_ADAPTIVE && previously_armed) {
        int32_t evaluations = (int32_t)(ir->gate_evaluations - before);
        if (visited * INT64_C(2) >= ctx->schedule_count) {
            if (++ctx->sparse_samples == 2) {
                ctx->sparse_state = 1;
                ctx->sparse_retry = SPARSE_RETRY_TICKS;
                ctx->sparse_rejected_gates = evaluations;
                ctx->sparse_last_gates = evaluations;
                ctx->group_dirty = UINT64_MAX;
                ctx->group_sample_frames = ctx->group_sample_elided = 0;
                ctx->sparse_samples = 0;
            }
        } else ctx->sparse_samples = 0;
    }
    if (!ctx->ready_current) {
        for (int32_t chip = 0; chip < ctx->chip_count; chip++)
            if (ctx->ready_final[chip] >= 0) ctx->ready[chip] = ctx->ready_final[chip];
        ctx->ready_current = 1;
    }
    ctx->pending_arrivals = 1;
    ctx->pending_frame = ir->simulation_frame;
    return 1;
}

static inline int replay_dense_frame(scalar_context *ctx, int lazy_ready)
{
    ir_context *ir = &ctx->ir;
    int watch_groups = lazy_ready && ctx->group_count != 0 && ctx->group_sample_frames >= 0;
    int sampling = watch_groups && ctx->group_sample_frames < GROUP_SAMPLE_FRAMES;
    int64_t old_elided = ctx->grouped_operations_avoided;
    for (int32_t input = 0; input < ir->root_input_count; input++)
        emit_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], watch_groups);
    int complete = lazy_ready ? replay_frame(ctx, 1, watch_groups) : replay_frame(ctx, 0, 0);
    if (complete && sampling) {
        ctx->group_sample_elided += (int32_t)(ctx->grouped_operations_avoided - old_elided);
        /* Cover at least one eighth of the schedule. Otherwise use ungrouped
         * replay until reorder invalidates every watch and restarts sampling. */
        if (++ctx->group_sample_frames == GROUP_SAMPLE_FRAMES &&
            (int64_t)ctx->group_sample_elided * 8 < (int64_t)ctx->schedule_count * GROUP_SAMPLE_FRAMES)
            ctx->group_sample_frames = -1;
    }
    return complete;
}

static __attribute__((noinline)) int32_t replay_adaptive_batch(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    int lazy_ready = ctx->ready_plan >= READY_REPLAY;
    const uint32_t *seeds = ctx->frame_seeds;
    int32_t requested = ir->max_steps;
    for (int32_t step = 0; step < ir->max_steps; step++) {
        if (lazy_ready && use_sparse(ctx)) {
            ir->pcg_state = seeds[step];
            advance_frame(ir);
            if (!replay_sparse_frame(ctx)) return -1;
        } else {
            if (!lazy_ready && ctx->sparse_state == 2) {
                ctx->sparse_state = 1;
                ctx->sparse_samples = 0;
            }
            int64_t before = ir->gate_evaluations;
            if (retained_step && legacy_frame(ir->simulation_frame)) {
                int32_t remaining = requested - step;
                int32_t sample = remaining < DENSE_SAMPLE_TICKS ? remaining : DENSE_SAMPLE_TICKS;
                ctx->frame_seeds = seeds + step;
                ir->max_steps = sample;
                int32_t complete = retained_step(ctx);
                ir->max_steps = requested;
                ctx->frame_seeds = seeds;
                if (complete <= 0) return -1;
                record_dense_sample(ctx, before, sample);
                step += sample - 1;
                continue;
            }
            ir->pcg_state = seeds[step];
            advance_frame(ir);
            if (!replay_dense_frame(ctx, lazy_ready)) return -1;
            record_dense_sample(ctx, before, 1);
        }
        ir->steps_done++;
        ir->real_steps++;
    }
    return ir->steps_done;
}

/* Buffers and all indexes are owned and validated by the IR host. */
EXPORT int32_t dls_scalar_step(scalar_context *ctx)
{
    int sparse = can_use_sparse(ctx);
    if (retained_step && !sparse && legacy_frame(ctx->ir.simulation_frame)) return retained_step(ctx);
    ir_context *ir = &ctx->ir;
    if (retained_step && legacy_frame(ir->simulation_frame) && ir->max_steps == 1 && ctx->sparse_policy == SPARSE_ADAPTIVE &&
        ctx->sparse_state != 2 && ctx->sparse_samples < 2) {
        /* Interactive players usually request one tick. The retained entry
         * already validates it and owns planning, seeds and dense sampling. */
        int64_t before = ir->gate_evaluations;
        int32_t complete = retained_step(ctx);
        if (complete > 0) {
            if (ctx->sparse_retry > 0) ctx->sparse_retry--;
            record_dense_sample(ctx, before, 1);
        }
        return complete;
    }
    if (ir->max_steps < 1 || ir->max_steps > 99 ||
        (ctx->buzzer_notes && ir->max_steps != 1) ||
        ir->simulation_frame % 100 == 0 || ir->max_steps > ordinary_span(ir->simulation_frame) ||
        !valid_span(ir->simulation_frame, ir->max_steps) ||
        ctx->chip_count < 1 || ctx->edge_count < 0 || ctx->schedule_count < 0 ||
        ctx->schedule_count > (int64_t)ctx->chip_count * 2)
        return 0;
    if (ctx->ready_plan == READY_UNPLANNED) plan_readiness(ctx);
    if (sparse) return replay_adaptive_batch(ctx);
    int lazy_ready = ctx->ready_plan >= READY_REPLAY;
    for (int32_t step = 0; step < ir->max_steps; step++) {
        ir->pcg_state = ctx->frame_seeds[step];
        advance_frame(ir);
        if (!replay_dense_frame(ctx, lazy_ready)) return -1;
        ir->steps_done++;
        ir->real_steps++;
    }
    return ir->steps_done;
}

typedef struct {
    int32_t steps, frame, clock_period, forced_clock;
    int64_t pcg_calls;
    int32_t reorder_all, eager;
    const int64_t *keyboard_mask;
} scalar_command;

SIZE(scalar_command, 40);
OFFSET(scalar_command, keyboard_mask, 32);

EXPORT uint32_t dls_scalar_session_contract(void)
{
    return (2u << 16) | (uint32_t)sizeof(scalar_command);
}

EXPORT void dls_scalar_materialize_session(scalar_context *ctx)
{
    materialize_pending_arrivals(ctx);
}

EXPORT int32_t dls_scalar_run_session(scalar_context *ctx, const scalar_command *command)
{
    int32_t requested = command->steps, frame = command->frame;
    if (requested < 1 || requested > 99 || !valid_span(frame, requested) ||
        (command->reorder_all && requested != 1)) return 0;
    int32_t ordinary_limit = ordinary_span(frame);
    if (requested > ordinary_limit && (command->reorder_all || command->eager || ctx->buzzer_notes ||
                                      ctx->ready_plan != READY_FIXED_ORDER || !ctx->ready_current)) return 0;

    ir_context *ir = &ctx->ir;
    ir->simulation_frame = frame;
    ir->steps_per_clock_transition = command->clock_period;
    ir->forced_clock_state = command->forced_clock;
    ir->pcg_bool_calls = command->pcg_calls;
    ir->gate_evaluations = ctx->swaps = ctx->grouped_operations_avoided = 0;
    ctx->buzzer_note_count = 0;
    ctx->reorder_all = command->reorder_all;
    ctx->keyboard_mask = command->keyboard_mask;
    if (command->eager) ctx->ready_plan = READY_EAGER;

    const uint32_t *seeds = ctx->frame_seeds;
    int32_t completed = 0, real_steps = 0, result = 0;
    while (completed < requested) {
        int32_t phase = ir->simulation_frame % 100;
        int reorder = ctx->reorder_all || phase == 0;
        int32_t remaining = requested - completed;
        int32_t limit = reorder ? 1 : ordinary_span(ir->simulation_frame);
        ir->max_steps = remaining < limit ? remaining : limit;
        ir->steps_done = ir->real_steps = 0;
        ctx->frame_seeds = seeds + completed;
        result = reorder ? dls_scalar_reorder(ctx) : dls_scalar_step(ctx);
        completed += ir->steps_done;
        real_steps += ir->real_steps;
        if (result <= 0) break;
    }
    ctx->frame_seeds = seeds;
    ctx->keyboard_mask = NULL;
    ir->max_steps = requested;
    ir->steps_done = completed;
    ir->real_steps = real_steps;
    return result <= 0 ? result : completed;
}

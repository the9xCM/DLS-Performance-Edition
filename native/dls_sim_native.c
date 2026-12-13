#include "dls_ir_abi.h"
#include <string.h>

#define EXPORT __declspec(dllexport)
#define DISCONNECTED UINT32_C(0xffff0000)
#define SINGLE_BIT UINT32_C(0x00010001)
#define NAND_STABLE UINT32_C(0x40000000)
#define NAND_FANOUT_PROVEN UINT32_C(0x20000000)
#define NAND_PAIR_HEAD UINT32_C(0x10000000)
#define NAND_INPUT_SLOT UINT32_C(0x0fffffff)

enum { INPUTS, BUILTIN, OUTPUTS };
enum { READY_UNPLANNED, READY_EAGER, READY_REPLAY, READY_FIXED_ORDER };
enum { GROUP_SAMPLE_FRAMES = 8 };
enum { WATCH_NONE, WATCH_GROUPS, WATCH_SPARSE };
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
} scalar_context;

SIZE(scalar_operation, 16);
SIZE(scalar_pin, 16);
SIZE(scalar_arrival, 16);
SIZE(scalar_memory, 8);
SIZE(scalar_chip, 48);
SIZE(scalar_group, 8);
SIZE(scalar_context, 584);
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
    return ((uint32_t)DLS_IR_ABI_REVISION << 24) | (14u << 16) | (uint32_t)sizeof(scalar_context);
}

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
    uint64_t *parent = ctx->ir.l1_summary + (word >> 6);
    uint64_t member = UINT64_C(1) << (word & 63);
    if (!(*parent & member)) return 0;
    uint64_t *dirty = ctx->ir.l0_dirty + word;
    uint64_t bit = UINT64_C(1) << (chip & 63);
    if (!(*dirty & bit)) return 0;
    *dirty &= ~bit;
    if (!*dirty) *parent &= ~member;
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

static inline void invalidate_watch(scalar_context *ctx, int32_t slot, int watch)
{
    if (watch == WATCH_GROUPS) {
        ctx->group_dirty |= ctx->group_watch[slot];
    } else if (watch == WATCH_SPARSE) {
        for (int32_t i = ctx->watch_offsets[slot], end = ctx->watch_offsets[slot + 1]; i < end; i++) {
            int32_t operation = ctx->watch_operations[i];
            ctx->schedule_dirty[operation >> 6] |= UINT64_C(1) << (operation & 63);
        }
    }
}

static inline void emit_slot(scalar_context *ctx, int32_t slot, uint32_t value, int watch_groups)
{
    if (!watch_groups || ctx->ir.slots[slot] != value) {
        ctx->ir.slots[slot] = value;
        invalidate_watch(ctx, slot, watch_groups);
    }
}

static inline void propagate(scalar_context *ctx, int32_t start, int32_t count, int track_ready, int watch_groups)
{
    ir_context *ir = &ctx->ir;
    for (int32_t i = start; i < start + count; i++) {
        int32_t source = track_ready ? ctx->route_sources[i] : ctx->replay_sources[i];
        int32_t target = ir->aux_slots[i];
        if (source < 0) {
            uint32_t incoming = ir->slots[~source];
            if (incoming != ir->slots[target]) {
                ir->slots[target] = incoming;
                mark_target(ctx, target);
                invalidate_watch(ctx, target, watch_groups);
            }
            continue;
        }
        scalar_arrival *arrival = &ctx->arrivals[target];
        int32_t arrived = arrival->frame == ir->simulation_frame ? arrival->count : 0;
        uint32_t incoming = ir->slots[source];
        uint32_t previous = ir->slots[target];
        if (arrived > 0) {
            uint32_t any = incoming | previous;
            uint32_t both = incoming & previous;
            uint32_t low = (random_bool(ir) ? any : both) & UINT32_C(0xffff);
            uint32_t floating = any >> 16;
            incoming = (low & ~floating) | (any & floating) | (both & UINT32_C(0xffff0000));
        }
        if (arrived == 0 || incoming != previous) {
            arrival->source = ctx->pins[source].id;
            arrival->owner = ctx->pins[source].parent_id;
        }
        arrival->frame = ir->simulation_frame;
        arrival->count = arrived + 1;
        if (incoming != previous) {
            ir->slots[target] = incoming;
            mark_target(ctx, target);
            invalidate_watch(ctx, target, watch_groups);
        }
        if (track_ready) {
            const scalar_pin *pin = &ctx->pins[target];
            if (arrival->count == pin->ready_after) ctx->ready[pin->owner]++;
        }
    }
}

/* A fault leaves the pin, RNG and memory state at the point where stock throws. */
static inline int evaluate(scalar_context *ctx, int32_t chip, int watch_groups)
{
    ir_context *ir = &ctx->ir;
    gate_hot gate = ir->gates[ctx->gate_by_chip[chip]];
    uint32_t *input = ir->slots;
    ir->gate_evaluations++;
    switch (gate.op) {
    case NOP: break;
    case NAND:
        emit_slot(ctx, gate.out0, 1u ^ ((input[gate.in0] & input[gate.in0 + 1]) & 1u), watch_groups);
        break;
    case CLOCK:
        emit_slot(ctx, gate.out0, ir->forced_clock_state >= 0 ? ir->forced_clock_state == 1 :
            ir->steps_per_clock_transition != 0 && ((ir->simulation_frame / ir->steps_per_clock_transition) & 1) == 0, watch_groups);
        break;
    case KEY: {
        uint16_t key = (uint16_t)ir->memory_arena[ctx->memory[chip].start];
        int bit = key >= 'A' && key <= 'Z' ? key - 'A' :
            key >= '0' && key <= '9' ? key - '0' + 26 : -1;
        emit_slot(ctx, gate.out0, bit >= 0 &&
            (((uint64_t)__atomic_load_n(ctx->keyboard_mask, __ATOMIC_SEQ_CST) >> bit) & 1u), watch_groups);
        break;
    }
    case PULSE: {
        uint32_t *words = ir->memory_arena + ctx->memory[chip].start;
        uint32_t value = input[gate.in0];
        uint32_t high = value & 1u;
        if (words[1] == 0 && high && words[2] == 0) words[1] = words[0];
        if (words[1] > 0) {
            words[1]--;
            emit_slot(ctx, gate.out0, 1, watch_groups);
        } else emit_slot(ctx, gate.out0, value >> 16 ? DISCONNECTED : 0, watch_groups);
        words[2] = high;
        break;
    }
    case RAM8: {
        uint32_t *words = ir->memory_arena + ctx->memory[chip].start;
        uint16_t address = (uint16_t)input[gate.in0];
        uint32_t high = input[gate.in0 + 4] & 1u;
        int rising = high && words[256] == 0;
        words[256] = high;
        if (rising && (input[gate.in0 + 3] & 1u))
            memset(words, 0, 256 * sizeof(*words));
        if (address >= 257) return 0;
        if (rising && !(input[gate.in0 + 3] & 1u) && (input[gate.in0 + 2] & 1u))
            words[address] = (uint16_t)input[gate.in0 + 1];
        emit_slot(ctx, gate.out0, (uint16_t)words[address], watch_groups);
        break;
    }
    case ROM256X16: {
        scalar_memory layout = ctx->memory[chip];
        uint16_t address = (uint16_t)input[gate.in0];
        if (address >= layout.length) return 0;
        uint32_t value = ir->memory_arena[layout.start + address];
        emit_slot(ctx, gate.out0, (value >> 8) & 255u, watch_groups);
        emit_slot(ctx, gate.out0 + 1, value & 255u, watch_groups);
        break;
    }
    case DISPLAY_RGB:
    case DISPLAY_DOT: {
        enum { pixels = 256, clock_word = pixels * 2 };
        uint32_t *words = ir->memory_arena + ctx->memory[chip].start;
        int rgb = gate.op == DISPLAY_RGB;
        int32_t control = gate.in0 + (rgb ? 4 : 2);
        uint32_t address = (uint16_t)input[gate.in0];
        uint32_t high = input[control + 3] & 1u;
        int rising = high && words[clock_word] == 0;
        words[clock_word] = high;
        if (rising) {
            if (input[control] & 1u) {
                memset(words + pixels, 0, pixels * sizeof(*words));
            } else if (input[control + 1] & 1u) {
                /* Stock indexes the full state array, including the clock word. */
                uint32_t write_index = pixels + address;
                if (write_index > clock_word) return 0;
                uint32_t pixel = (uint16_t)input[gate.in0 + 1];
                if (rgb) {
                    pixel |= (uint32_t)(uint16_t)input[gate.in0 + 2] << 4;
                    pixel |= (uint32_t)(uint16_t)input[gate.in0 + 3] << 8;
                }
                words[write_index] = pixel;
            }
            if (input[control + 2] & 1u)
                memcpy(words, words + pixels, pixels * sizeof(*words));
        }
        if (address > clock_word) return 0;
        uint32_t pixel = words[address];
        if (rgb) {
            emit_slot(ctx, gate.out0, pixel & 15u, watch_groups);
            emit_slot(ctx, gate.out0 + 1, (pixel >> 4) & 15u, watch_groups);
            emit_slot(ctx, gate.out0 + 2, (pixel >> 8) & 15u, watch_groups);
        } else emit_slot(ctx, gate.out0, (uint16_t)pixel, watch_groups);
        break;
    }
    case BUZZER: {
        uint32_t volume = (uint16_t)input[gate.in0 + 1];
        if (volume == 0) break;
        uint32_t pitch = (uint16_t)input[gate.in0];
        /* Preserve order and include the faulting note for the host replay. */
        ctx->buzzer_notes[ctx->buzzer_note_count++] = (volume << 16) | pitch;
        if (pitch >= 256) return 0;
        break;
    }
    case TRI_STATE:
        emit_slot(ctx, gate.out0, (input[gate.in0 + 1] & 1u) ? input[gate.in0] : DISCONNECTED, watch_groups);
        break;
    case BUS_COPY:
        emit_slot(ctx, gate.out0, input[gate.in0], watch_groups);
        break;
    case SPLIT4:
    case SPLIT8: {
        int width = gate.op == SPLIT4 ? 4 : 8;
        uint32_t value = input[gate.in0];
        for (int i = 0; i < width; i++)
            emit_slot(ctx, gate.out0 + i, (value >> (width - i - 1)) & SINGLE_BIT, watch_groups);
        break;
    }
    case SPLIT8_4: {
        uint32_t value = input[gate.in0];
        emit_slot(ctx, gate.out0, (value >> 4) & UINT32_C(0x000f000f), watch_groups);
        emit_slot(ctx, gate.out0 + 1, value & UINT32_C(0x000f000f), watch_groups);
        break;
    }
    case MERGE4:
    case MERGE8: {
        int width = gate.op == MERGE4 ? 4 : 8;
        uint32_t value = 0;
        for (int i = 0; i < width; i++)
            value |= (input[gate.in0 + i] & SINGLE_BIT) << (width - i - 1);
        emit_slot(ctx, gate.out0, value, watch_groups);
        break;
    }
    case MERGE4_8: {
        uint32_t high = input[gate.in0], low = input[gate.in0 + 1];
        emit_slot(ctx, gate.out0, ((low | (high << 4)) & UINT32_C(0xffff)) |
            (low & UINT32_C(0x000f0000)) | ((high & UINT32_C(0x000f0000)) << 4), watch_groups);
        break;
    }
    }
    return 1;
}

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
static int replay_sparse_frame(scalar_context *ctx);

EXPORT int32_t dls_scalar_reorder(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    if (ir->max_steps != 1 || ir->simulation_frame < 0 || ir->simulation_frame == INT32_MAX ||
        (!ctx->reorder_all && ir->simulation_frame % 100 != 0) || ctx->chip_count < 1)
        return 0;
    if (!ctx->reorder_all && ctx->ready_plan == READY_FIXED_ORDER && ctx->ready_current) {
        ir->pcg_state = ctx->frame_seeds[0];
        ir->simulation_frame++;
        if (ctx->watch_offsets) {
            int complete = replay_sparse_frame(ctx);
            ir->real_steps = ir->steps_done = complete;
            return complete ? 1 : -1;
        }
        int watch_groups = ctx->group_count != 0 && ctx->group_sample_frames >= 0;
        for (int32_t input = 0; input < ir->root_input_count; input++)
            emit_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], watch_groups);
        int complete = replay_frame(ctx, 1, watch_groups);
        /* Keep watches maintained by replay. If sampling had disabled
         * them, invalidate the old masks before enabling them again. */
        if (!watch_groups) ctx->group_dirty = UINT64_MAX;
        ctx->group_sample_frames = ctx->group_sample_elided = 0;
        ir->real_steps = ir->steps_done = complete;
        return complete ? 1 : -1;
    }
    materialize_pending_arrivals(ctx);
    ir->pcg_state = ctx->frame_seeds[0];
    ir->simulation_frame++;
    for (int32_t input = 0; input < ir->root_input_count; input++)
        ir->slots[ir->root_input_slots[input]] = ir->root_input_shadow[input];

    int complete = visit(ctx, 0, ctx->reorder_all);
    if (ctx->reorder_all || ctx->swaps != 0) {
        ctx->schedule_count = 0;
        append_schedule(ctx, 0, &ctx->schedule_count);
        ctx->ready_plan = READY_UNPLANNED;
        ctx->sparse_state = 0;
    }
    if (ctx->sparse_state) ctx->sparse_state = 1;
    ctx->ready_current = complete;
    ctx->group_dirty = UINT64_MAX;
    ctx->group_sample_frames = ctx->group_sample_elided = 0;
    ir->real_steps = ir->steps_done = complete;
    return complete ? 1 : -1;
}

/* A clean group can elide only deliveries with derived metadata and pure gates.
 * Any ordinary-frame change to a watched slot invalidates its groups. */
static int group_eligible(scalar_context *ctx, scalar_operation op)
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

static inline void replay_fused_nand(scalar_context *ctx, scalar_operation op, int32_t *kind, int watch_groups)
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
        emit_slot(ctx, out, value, watch_groups);
    } else {
        if (proven) return;
        value = slots[out];
    }
    for (int32_t edge = op.start, end = edge + op.count; edge < end; edge++) {
        int32_t target = ir->aux_slots[edge];
        if (value != slots[target]) {
            slots[target] = value;
            mark_target(ctx, target);
            invalidate_watch(ctx, target, watch_groups);
        }
    }
    /* Only an executed delivery can establish equality after compilation. */
    if (!proven && (tag & NAND_STABLE) != 0) *kind = op.kind + (int32_t)NAND_FANOUT_PROVEN;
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
    for (int32_t edge = op.start, end = op.start + op.count; edge < end; edge++) {
        record_sparse_watch(ctx, ctx->route_sources[edge], index, fill);
        record_sparse_watch(ctx, ctx->ir.aux_slots[edge], index, fill);
    }
    if (is_builtin(op.kind)) {
        const scalar_chip *chip = &ctx->chips[op.chip];
        for (int32_t i = chip->in_slot; i < chip->in_slot + chip->in_slots; i++)
            record_sparse_watch(ctx, i, index, fill);
        for (int32_t i = chip->out_slot; i < chip->out_slot + chip->out_slots; i++)
            record_sparse_watch(ctx, i, index, fill);
    }
}

static void plan_sparse(scalar_context *ctx, size_t word_count)
{
    size_t slots = (size_t)ctx->ir.slot_count;
    memset(ctx->watch_offsets, 0, (slots + 1) * sizeof(*ctx->watch_offsets));
    memset(ctx->schedule_required, 0, word_count * sizeof(*ctx->schedule_required));
    for (int32_t i = 0; i < ctx->schedule_count; i++) {
        if (group_eligible(ctx, ctx->schedule[i])) record_operation_watches(ctx, i, 0);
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
}

static int replay_sparse_frame(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    size_t word_count = ((size_t)ctx->schedule_count + 63) / 64;
    if (ctx->sparse_state == 0) plan_sparse(ctx, word_count);
    if (ctx->sparse_state < 2 && word_count != 0) {
        memset(ctx->schedule_dirty, 0xff, word_count * sizeof(*ctx->schedule_dirty));
        unsigned tail = (unsigned)ctx->schedule_count & 63;
        if (tail) ctx->schedule_dirty[word_count - 1] = (UINT64_C(1) << tail) - 1;
        ctx->sparse_state = 2;
    }
    for (int32_t input = 0; input < ir->root_input_count; input++)
        emit_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], WATCH_SPARSE);

    int32_t visited = 0;
    for (size_t word = 0; word < word_count; word++) {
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
            *dirty &= ~bit;
            scalar_operation op = ctx->schedule[index];
            if (op.kind < 0) {
                replay_fused_nand(ctx, op, &ctx->schedule[index].kind, WATCH_SPARSE);
            } else {
                if (op.kind == BUILTIN && take(ctx, op.chip) && !evaluate(ctx, op.chip, WATCH_SPARSE)) {
                    ctx->grouped_operations_avoided += index - visited;
                    restore_ready_prefix(ctx, index);
                    ctx->sparse_state = 1;
                    return 0;
                }
                propagate(ctx, op.start, op.count, 0, WATCH_SPARSE);
            }
            visited++;
        }
    }
    ctx->grouped_operations_avoided += ctx->schedule_count - visited;
    if (!ctx->ready_current) {
        for (int32_t chip = 0; chip < ctx->chip_count; chip++)
            if (ctx->ready_final[chip] >= 0) ctx->ready[chip] = ctx->ready_final[chip];
        ctx->ready_current = 1;
    }
    ctx->pending_arrivals = 1;
    ctx->pending_frame = ir->simulation_frame;
    return 1;
}

/* Buffers and all indexes are owned and validated by the IR host. */
EXPORT int32_t dls_scalar_step(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    if (ir->max_steps < 1 || ir->max_steps > 99 || ir->simulation_frame < 0 ||
        (ctx->buzzer_notes && ir->max_steps != 1) ||
        ir->simulation_frame % 100 == 0 || ir->max_steps > 100 - ir->simulation_frame % 100 ||
        ir->simulation_frame > INT32_MAX - ir->max_steps ||
        ctx->chip_count < 1 || ctx->edge_count < 0 || ctx->schedule_count < 0 ||
        ctx->schedule_count > (int64_t)ctx->chip_count * 2)
        return 0;
    if (ctx->ready_plan == READY_UNPLANNED) plan_readiness(ctx);
    for (int32_t step = 0; step < ir->max_steps; step++) {
        ir->pcg_state = ctx->frame_seeds[step];
        ir->simulation_frame++;
        int lazy_ready = ctx->ready_plan >= READY_REPLAY;
        if (lazy_ready && ctx->watch_offsets) {
            if (!replay_sparse_frame(ctx)) return -1;
            ir->steps_done++;
            ir->real_steps++;
            continue;
        }
        if (!lazy_ready && ctx->sparse_state != 0) ctx->sparse_state = 1;
        int watch_groups = lazy_ready && ctx->group_count != 0 && ctx->group_sample_frames >= 0;
        int sampling = watch_groups && ctx->group_sample_frames < GROUP_SAMPLE_FRAMES;
        int64_t old_elided = ctx->grouped_operations_avoided;
        for (int32_t input = 0; input < ir->root_input_count; input++)
            emit_slot(ctx, ir->root_input_slots[input], ir->root_input_shadow[input], watch_groups);
        int complete = lazy_ready ? replay_frame(ctx, 1, watch_groups) : replay_frame(ctx, 0, 0);
        if (!complete) return -1;
        if (sampling) {
            ctx->group_sample_elided += (int32_t)(ctx->grouped_operations_avoided - old_elided);
            /* Cover at least one eighth of the schedule. Otherwise use ungrouped
             * replay until reorder invalidates every watch and restarts sampling. */
            if (++ctx->group_sample_frames == GROUP_SAMPLE_FRAMES &&
                (int64_t)ctx->group_sample_elided * 8 < (int64_t)ctx->schedule_count * GROUP_SAMPLE_FRAMES)
                ctx->group_sample_frames = -1;
        }
        ir->steps_done++;
        ir->real_steps++;
    }
    return ir->steps_done;
}

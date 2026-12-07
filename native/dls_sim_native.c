#include "dls_ir_abi.h"
#include <string.h>

#define EXPORT __declspec(dllexport)
#define DISCONNECTED UINT32_C(0xffff0000)
#define SINGLE_BIT UINT32_C(0x00010001)

enum { INPUTS, BUILTIN, OUTPUTS };
enum { NOP = 0, NAND = 1, CLOCK = 3, TRI_STATE = 4, KEY = 5, PULSE = 6, SPLIT4 = 7, SPLIT8_4 = 8,
       SPLIT8 = 9, MERGE4 = 10, MERGE8 = 11, MERGE4_8 = 12, BUS_COPY = 14,
       RAM8 = 15, ROM256X16 = 16 };

typedef struct { int32_t kind, chip, start, count; } scalar_operation;
typedef struct { int32_t id, parent_id, owner, ready_after; } scalar_pin;
typedef struct { int32_t frame, count, source, owner; } scalar_arrival;
typedef struct { int32_t start, length; } scalar_memory;

typedef struct {
    ir_context ir;
    const scalar_operation *schedule;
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
    int32_t reserved;
    const scalar_memory *memory;
    const int64_t *keyboard_mask;
} scalar_context;

SIZE(scalar_operation, 16);
SIZE(scalar_pin, 16);
SIZE(scalar_arrival, 16);
SIZE(scalar_memory, 8);
SIZE(scalar_context, 392);
OFFSET(scalar_context, schedule, 296);
OFFSET(scalar_context, frame_seeds, 344);
OFFSET(scalar_context, schedule_count, 360);
OFFSET(scalar_context, memory, 376);
OFFSET(scalar_context, keyboard_mask, 384);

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
    return ((uint32_t)DLS_IR_ABI_REVISION << 24) | (4u << 16) | (uint32_t)sizeof(scalar_context);
}

static inline int random_bool(ir_context *ir)
{
    uint32_t state = ir->pcg_state * UINT32_C(747796405) + UINT32_C(2891336453);
    uint32_t word = ((state >> ((state >> 28) + 4)) ^ state) * UINT32_C(277803737);
    ir->pcg_state = state;
    ir->pcg_bool_calls++;
    return ((word >> 22) ^ word) < UINT32_C(2147483647);
}

static inline void mark(scalar_context *ctx, int32_t chip)
{
    if (!ctx->pure[chip]) return;
    int32_t word = chip >> 6;
    ctx->ir.l0_dirty[word] |= UINT64_C(1) << (chip & 63);
    ctx->ir.l1_summary[word >> 6] |= UINT64_C(1) << (word & 63);
}

static inline int take(scalar_context *ctx, int32_t chip)
{
    if (!ctx->pure[chip]) return 1;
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

static inline void propagate(scalar_context *ctx, int32_t start, int32_t count)
{
    ir_context *ir = &ctx->ir;
    for (int32_t i = start; i < start + count; i++) {
        int32_t source = ctx->route_sources[i];
        int32_t target = ir->aux_slots[i];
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
        ir->slots[target] = incoming;
        scalar_pin pin = ctx->pins[target];
        if (incoming != previous) mark(ctx, pin.owner);
        if (arrival->count == pin.ready_after) ctx->ready[pin.owner]++;
    }
}

/* A fault leaves the pin, RNG and memory state at the point where stock throws. */
static inline int evaluate(scalar_context *ctx, int32_t chip)
{
    ir_context *ir = &ctx->ir;
    gate_hot gate = ir->gates[ctx->gate_by_chip[chip]];
    uint32_t *input = ir->slots;
    uint32_t *output = ir->slots;
    ir->gate_evaluations++;
    switch (gate.op) {
    case NOP: break;
    case NAND:
        output[gate.out0] = 1u ^ ((input[gate.in0] & input[gate.in0 + 1]) & 1u);
        break;
    case CLOCK:
        output[gate.out0] = ir->forced_clock_state >= 0 ? ir->forced_clock_state == 1 :
            ir->steps_per_clock_transition != 0 && ((ir->simulation_frame / ir->steps_per_clock_transition) & 1) == 0;
        break;
    case KEY: {
        uint16_t key = (uint16_t)ir->memory_arena[ctx->memory[chip].start];
        int bit = key >= 'A' && key <= 'Z' ? key - 'A' :
            key >= '0' && key <= '9' ? key - '0' + 26 : -1;
        output[gate.out0] = bit >= 0 &&
            (((uint64_t)__atomic_load_n(ctx->keyboard_mask, __ATOMIC_SEQ_CST) >> bit) & 1u);
        break;
    }
    case PULSE: {
        uint32_t *words = ir->memory_arena + ctx->memory[chip].start;
        uint32_t value = input[gate.in0];
        uint32_t high = value & 1u;
        if (words[1] == 0 && high && words[2] == 0) words[1] = words[0];
        if (words[1] > 0) {
            words[1]--;
            output[gate.out0] = 1;
        } else output[gate.out0] = value >> 16 ? DISCONNECTED : 0;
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
        output[gate.out0] = (uint16_t)words[address];
        break;
    }
    case ROM256X16: {
        scalar_memory layout = ctx->memory[chip];
        uint16_t address = (uint16_t)input[gate.in0];
        if (address >= layout.length) return 0;
        uint32_t value = ir->memory_arena[layout.start + address];
        output[gate.out0] = (value >> 8) & 255u;
        output[gate.out0 + 1] = value & 255u;
        break;
    }
    case TRI_STATE:
        output[gate.out0] = (input[gate.in0 + 1] & 1u) ? input[gate.in0] : DISCONNECTED;
        break;
    case BUS_COPY:
        output[gate.out0] = input[gate.in0];
        break;
    case SPLIT4:
    case SPLIT8: {
        int width = gate.op == SPLIT4 ? 4 : 8;
        uint32_t value = input[gate.in0];
        for (int i = 0; i < width; i++)
            output[gate.out0 + i] = (value >> (width - i - 1)) & SINGLE_BIT;
        break;
    }
    case SPLIT8_4: {
        uint32_t value = input[gate.in0];
        output[gate.out0] = (value >> 4) & UINT32_C(0x000f000f);
        output[gate.out0 + 1] = value & UINT32_C(0x000f000f);
        break;
    }
    case MERGE4:
    case MERGE8: {
        int width = gate.op == MERGE4 ? 4 : 8;
        uint32_t value = 0;
        for (int i = 0; i < width; i++)
            value |= (input[gate.in0 + i] & SINGLE_BIT) << (width - i - 1);
        output[gate.out0] = value;
        break;
    }
    case MERGE4_8: {
        uint32_t high = input[gate.in0], low = input[gate.in0 + 1];
        output[gate.out0] = ((low | (high << 4)) & UINT32_C(0xffff)) |
            (low & UINT32_C(0x000f0000)) | ((high & UINT32_C(0x000f0000)) << 4);
        break;
    }
    }
    return 1;
}

/* Buffers and all indexes are owned and validated by the IR host. */
EXPORT int32_t dls_scalar_step(scalar_context *ctx)
{
    ir_context *ir = &ctx->ir;
    if (ir->max_steps < 1 || ir->max_steps > 99 || ir->simulation_frame < 0 ||
        ir->simulation_frame % 100 == 0 || ir->max_steps > 100 - ir->simulation_frame % 100 ||
        ir->simulation_frame > INT32_MAX - ir->max_steps ||
        ctx->chip_count < 1 || ctx->edge_count < 0 || ctx->schedule_count < 0 ||
        ctx->schedule_count > (int64_t)ctx->chip_count * 2)
        return 0;
    for (int32_t step = 0; step < ir->max_steps; step++) {
        ir->pcg_state = ctx->frame_seeds[step];
        ir->simulation_frame++;
        for (int32_t input = 0; input < ir->root_input_count; input++)
            ir->slots[ir->root_input_slots[input]] = ir->root_input_shadow[input];
        for (int32_t i = 0; i < ctx->schedule_count; i++) {
            scalar_operation op = ctx->schedule[i];
            if (op.kind == BUILTIN && take(ctx, op.chip) && !evaluate(ctx, op.chip)) return -1;
            propagate(ctx, op.start, op.count);
            if (op.kind != INPUTS) ctx->ready[op.chip] = 0;
        }
        ir->steps_done++;
        ir->real_steps++;
    }
    return ir->steps_done;
}

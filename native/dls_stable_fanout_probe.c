/* DEVELOPMENT DIAGNOSTIC. Compare local lowering against generic replay. */
#include "dls_sim_native.c"
#include <assert.h>
#include <stdio.h>

#define TEST_STABLE UINT32_C(0x40000000)
#define TEST_PROVEN UINT32_C(0x20000000)

enum { NO_OTHER_WRITE, SOURCE_ARRIVAL, ROOT_INJECTION, BUILTIN_ASSIGNMENT };

typedef struct {
    scalar_context ctx;
    scalar_operation schedule[4];
    scalar_group group;
    uint32_t slots[11];
    uint8_t ready_events[4];
    int32_t targets[4], replay_sources[4];
    int32_t ready_counts[11], ready[4], ready_final[4], dirty_owners[11];
    uint64_t l0_dirty[1], l1_summary[1], group_watch[11];
    scalar_arrival arrivals[11];
} fixture;

static void configure(fixture *f, int other_write, int chain_pair)
{
    static const scalar_pin pins[11] = {
        {10, 1, 1, 1}, {11, 1, 1, 0}, {12, 1, 1, 0},
        {13, 2, 2, 1}, {14, 2, 2, 0}, {15, 2, 2, 0},
        {16, 3, 3, 0}, {17, 3, 3, 2}, {18, 3, 3, 0}, {19, 3, 3, 0}, {20, 0, 0, 0}
    };
    static const scalar_chip chips[4] = {
        {.in_slot = 10, .in_slots = 1},
        {.in_slot = 0, .in_slots = 2, .out_slot = 2, .out_slots = 1},
        {.in_slot = 3, .in_slots = 2, .out_slot = 5, .out_slots = 1},
        {.in_slot = 6, .in_slots = 2, .out_slot = 8, .out_slots = 2}
    };
    static gate_hot gates[3] = {
        {.op = NAND, .in0 = 0, .out0 = 2},
        {.op = NAND, .in0 = 3, .out0 = 5},
        {.op = ROM256X16, .in0 = 6, .out0 = 8}
    };
    static const scalar_operation schedule[4] = {
        {INPUTS, 0, 0, 1}, {BUILTIN, 1, 1, 2}, {BUILTIN, 2, 3, 1}, {BUILTIN, 3, 4, 0}
    };
    static const int32_t sources[4] = {10, 2, 2, 5};
    static const int32_t targets[4] = {7, 3, 0, 7};
    static const uint8_t pure[4] = {0, 1, 1, 0};
    static const int32_t gate_by_chip[4] = {-1, 0, 1, 2};
    static const scalar_memory memory[4] = {{0, 0}, {0, 0}, {0, 0}, {0, 1}};
    static uint32_t arena[1] = {UINT32_C(0xfeed)};
    static const uint32_t signals[11] = {0, 0, 1, DISCONNECTED, 1, DISCONNECTED, 0, 3, 0, 0, 1};
    memset(f, 0, sizeof(*f));
    memcpy(f->schedule, schedule, sizeof(schedule));
    memcpy(f->targets, targets, sizeof(targets));
    if (chain_pair) f->targets[0] = 4;
    memcpy(f->slots, signals, sizeof(signals));
    if (other_write == SOURCE_ARRIVAL) f->targets[0] = 2;
    if (other_write == ROOT_INJECTION) f->targets[2] = 10;
    if (other_write == BUILTIN_ASSIGNMENT) f->targets[2] = 5;
    for (int32_t slot = 0; slot < 11; slot++)
        f->dirty_owners[slot] = pure[pins[slot].owner] ? pins[slot].owner : -1;
    f->l0_dirty[0] = 6;
    f->l1_summary[0] = 1;
    f->ctx = (scalar_context){
        .ir = {.slots = f->slots, .gates = gates, .aux_slots = f->targets,
            .l0_dirty = f->l0_dirty, .l1_summary = f->l1_summary, .slot_count = 11, .memory_arena = arena},
        .schedule = f->schedule, .pins = pins, .gate_by_chip = gate_by_chip, .ready = f->ready,
        .arrivals = f->arrivals, .pure = pure, .route_sources = sources, .schedule_count = 4,
        .chip_count = 4, .edge_count = 4, .memory = memory, .ready_final = f->ready_final,
        .ready_counts = f->ready_counts, .ready_events = f->ready_events, .replay_sources = f->replay_sources,
        .group_watch = f->group_watch, .groups = &f->group, .chips = chips, .dirty_owners = f->dirty_owners
    };
    plan_readiness(&f->ctx);
    assert(f->ctx.ready_plan >= READY_REPLAY);
    f->ctx.group_dirty = 0;
    for (uint32_t i = 0; i < 11; i++) f->group_watch[i] = UINT64_C(1) << i;
}

static int verify(int other_write)
{
    fixture a, b;
    configure(&a, other_write, 0);
    configure(&b, other_write, 0);
    uint32_t tag = (uint32_t)a.schedule[1].kind;
    int eligible = other_write == NO_OTHER_WRITE;
    if (a.schedule[1].kind >= 0 || ((tag & TEST_STABLE) != 0) != eligible || (tag & TEST_PROVEN) != 0) {
        fprintf(stderr, "Expected a fused, unproven tag with eligibility %d for writer %d.\n", eligible, other_write);
        return 0;
    }
    for (int32_t i = 1; i < 4; i++) b.schedule[i].kind = BUILTIN;
    for (int32_t frame = 1; frame <= 7; frame++) {
        a.slots[6] = b.slots[6] = frame == 3;
        a.slots[10] = b.slots[10] = (uint32_t)(frame & 1);
        if (frame == 4) {
            a.slots[1] = b.slots[1] = 1;
            mark_target(&a.ctx, 1);
            mark_target(&b.ctx, 1);
        }
        a.ctx.ir.simulation_frame = b.ctx.ir.simulation_frame = frame;
        a.ctx.ir.pcg_state = b.ctx.ir.pcg_state = (uint32_t)(frame + 17);
        int lazy_ready = frame != 6;
        int watch_groups = frame % 2;
        if (!lazy_ready) {
            materialize_pending_arrivals(&a.ctx);
            materialize_pending_arrivals(&b.ctx);
        }
        int complete = replay_frame(&a.ctx, lazy_ready, watch_groups);
        assert(complete == (frame != 3));
        assert(complete == replay_frame(&b.ctx, lazy_ready, watch_groups));
        assert((((uint32_t)a.schedule[1].kind & TEST_PROVEN) != 0) == eligible);
        assert(memcmp(a.slots, b.slots, sizeof(a.slots)) == 0);
        assert(memcmp(a.ready, b.ready, sizeof(a.ready)) == 0);
        assert(memcmp(a.arrivals, b.arrivals, sizeof(a.arrivals)) == 0);
        assert(a.l0_dirty[0] == b.l0_dirty[0] && a.l1_summary[0] == b.l1_summary[0]);
        assert(a.ctx.group_dirty == b.ctx.group_dirty);
        assert(a.ctx.ir.pcg_state == b.ctx.ir.pcg_state && a.ctx.ir.pcg_bool_calls == b.ctx.ir.pcg_bool_calls);
        assert(a.ctx.ir.gate_evaluations == b.ctx.ir.gate_evaluations);
        assert(a.ctx.pending_arrivals == b.ctx.pending_arrivals && a.ctx.pending_frame == b.ctx.pending_frame);
    }
    plan_readiness(&a.ctx);
    assert(((uint32_t)a.schedule[1].kind & TEST_PROVEN) == 0);
    return 1;
}

static void verify_pair(void)
{
    fixture paired, base;
    configure(&paired, NO_OTHER_WRITE, 1);
    configure(&base, NO_OTHER_WRITE, 1);
    paired.group = base.group = (scalar_group){0, 4};
    paired.ctx.group_count = base.ctx.group_count = 1;
    plan_nand_pairs(&paired.ctx);
    assert(((uint32_t)paired.schedule[1].kind & NAND_PAIR_HEAD) != 0);

    for (int32_t frame = 1; frame <= 7; frame++) {
        paired.ctx.ir.simulation_frame = base.ctx.ir.simulation_frame = frame;
        paired.ctx.ir.pcg_state = base.ctx.ir.pcg_state = (uint32_t)frame;
        paired.ctx.group_dirty |= 1;
        base.ctx.group_dirty |= 1;
        paired.slots[6] = base.slots[6] = frame == 4;
        paired.slots[10] = base.slots[10] = frame < 5;
        if (frame == 6) {
            paired.slots[1] = base.slots[1] = 1;
            mark_target(&paired.ctx, 1);
            mark_target(&base.ctx, 1);
        }
        if (frame == 3) {
            assert((paired.l0_dirty[0] & 6) == 0);
            assert(((uint32_t)paired.schedule[1].kind & (uint32_t)paired.schedule[2].kind & NAND_FANOUT_PROVEN) != 0);
        }
        int complete = replay_frame(&paired.ctx, 1, 1);
        assert(complete == (frame != 4));
        assert(complete == replay_frame(&base.ctx, 1, 1));
        materialize_pending_arrivals(&paired.ctx);
        materialize_pending_arrivals(&base.ctx);
        assert(memcmp(paired.slots, base.slots, sizeof(paired.slots)) == 0);
        assert(memcmp(paired.ready, base.ready, sizeof(paired.ready)) == 0);
        assert(memcmp(paired.arrivals, base.arrivals, sizeof(paired.arrivals)) == 0);
        assert(paired.ctx.group_dirty == base.ctx.group_dirty);
        assert(paired.l0_dirty[0] == base.l0_dirty[0] && paired.l1_summary[0] == base.l1_summary[0]);
        assert(paired.ctx.ir.gate_evaluations == base.ctx.ir.gate_evaluations);
        assert(paired.ctx.ir.pcg_state == base.ctx.ir.pcg_state && paired.ctx.ir.pcg_bool_calls == base.ctx.ir.pcg_bool_calls);
    }
}

static void verify_periodic_readiness_proof(void)
{
    fixture f;
    configure(&f, NO_OTHER_WRITE, 0);
    const int32_t children[] = {1, 2};
    int32_t child_order[2];
    memcpy(child_order, children, sizeof(children));
    scalar_chip chips[4];
    memcpy(chips, f.ctx.chips, sizeof(chips));
    f.ctx.chips = chips;
    f.ctx.children = child_order;

    chips[0].child_count = 2;
    chips[0].in_count = 0;
    chips[1].is_bus = 1;
    chips[1].out_start = 0;
    chips[1].out_count = 1;
    chips[2].connected_inputs = 1;
    chips[2].out_count = 0;
    f.targets[0] = 3;
    f.ready_events[0] = 1;

    /* Arrival before the next frame survives the earlier child's reset. */
    f.ready_final[1] = 0;
    f.ready_final[2] = 1;
    assert(periodic_order_fixed(&f.ctx, 0));
    assert(f.ready_final[1] == 0 && f.ready_final[2] == 1);

    /* A bus prevents the swap, but stock still rolls when readiness fails. */
    f.ready_events[0] = 0;
    f.ready_final[2] = 0;
    assert(!periodic_order_fixed(&f.ctx, 0));
    assert(f.ready_final[1] == 0 && f.ready_final[2] == 0);
}
int main(void)
{
    for (int other_write = NO_OTHER_WRITE; other_write <= BUILTIN_ASSIGNMENT; other_write++)
        if (!verify(other_write)) return 1;
    verify_pair();
    verify_periodic_readiness_proof();
    puts("[DEV DIAGNOSTIC] Stable fanout and ordered NAND pairing matched through a ROM fault, eager fallback, and every excluded writer. Periodic readiness proof covers carried arrivals and draws before bus exclusions.");
    return 0;
}

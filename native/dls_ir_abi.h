#ifndef DLS_IR_ABI_H
#define DLS_IR_ABI_H
#include <stddef.h>
#include <stdint.h>


#define DLS_IR_ABI_REVISION 2
#define SIZE(type, expected) _Static_assert(sizeof(type) == (expected), #type " size")
#define OFFSET(type, field, expected) _Static_assert(offsetof(type, field) == (expected), #type "." #field)

typedef struct {
    uint8_t op, flags;
    uint16_t aux16;
    int32_t in0, in1, out0;
} gate_hot;

typedef struct {
    int32_t start, count;
    uint16_t flags;
    uint16_t reserved;
} slot_meta;

typedef struct {
    int32_t consumer_gate_pos, other_nand_slot, nand_out_slot;
} consumer_edge;

typedef struct {
    int32_t addr_slot, data_slot, write_slot, reset_slot, clock_slot, out_slot, mem_offset;
} ram_record;

typedef struct {
    int32_t addr_slot, out0_slot, out1_slot, mem_offset;
} rom_record;

typedef struct {
    int32_t in_start, out0_slot, out1_slot, out2_slot, mem_offset;
} display_record;

typedef struct {
    int32_t driver_start, driver_count, target_slot, pin_record_index, winner_driver_index, is_conflicting;
} merge_record;

typedef struct {
    int32_t source_slot, merge_state_index, source_pin_id, source_parent_chip_id, target_slot, target_pin_record_index;
} arrival_record;

typedef struct {
    int32_t last_frame, arrivals_this_frame;
    uint32_t state;
    int32_t latest_source_id, latest_source_parent_chip_id;
} arrival_state;

typedef struct {
    int32_t chip_node_index, gate_start, gate_count, slot_min, slot_max;
    uint8_t has_feedback_cuts, is_acyclic_cone;
    uint16_t reserved;
} region;

typedef struct {
    uint32_t *slots;
    gate_hot *gates;
    slot_meta *slot_meta;
    consumer_edge *edges;
    uint64_t *l0_dirty, *l1_summary, *l2_summary;
    int32_t *aux_slots;
    uint32_t *memory_arena, *pulse_state;
    ram_record *rams;
    rom_record *roms;
    display_record *displays;
    merge_record *merges;
    arrival_record *arrivals;
    arrival_state *arrival_states;
    int32_t *clock_gate_positions, *key_gate_positions, *root_input_slots;
    uint32_t *root_input_shadow;
    int32_t gate_count, slot_count, l0_words, l1_words, l2_words;
    int32_t clock_gate_count, key_gate_count, root_input_count, has_buzzer;
    int32_t simulation_frame, steps_per_clock_transition, forced_clock_state, last_clock_level;
    uint64_t key_mask, last_key_mask;
    uint32_t pcg_state;
    int64_t pcg_bool_calls;
    int32_t strict_prng_parity, has_dynamic_unready_cuts, has_arrival_merges;
    int32_t max_steps, steps_done, real_steps, idle_skipped_steps;
    int64_t gate_evaluations;
    int32_t handback_gate_pos, handback_reason;
} ir_context;

SIZE(void *, 8);
SIZE(gate_hot, 16);
SIZE(slot_meta, 12);
SIZE(consumer_edge, 12);
SIZE(ram_record, 28);
SIZE(rom_record, 16);
SIZE(display_record, 20);
SIZE(merge_record, 24);
SIZE(arrival_record, 24);
SIZE(arrival_state, 20);
SIZE(region, 24);
SIZE(ir_context, 296);
OFFSET(gate_hot, aux16, 2);
OFFSET(gate_hot, in0, 4);
OFFSET(gate_hot, in1, 8);
OFFSET(gate_hot, out0, 12);
OFFSET(slot_meta, count, 4);
OFFSET(slot_meta, flags, 8);
OFFSET(consumer_edge, other_nand_slot, 4);
OFFSET(consumer_edge, nand_out_slot, 8);
OFFSET(ram_record, mem_offset, 24);
OFFSET(rom_record, mem_offset, 12);
OFFSET(display_record, mem_offset, 16);
OFFSET(merge_record, is_conflicting, 20);
OFFSET(arrival_record, target_pin_record_index, 20);
OFFSET(arrival_state, state, 8);
OFFSET(region, has_feedback_cuts, 20);
OFFSET(region, is_acyclic_cone, 21);
OFFSET(ir_context, slots, 0);
OFFSET(ir_context, gates, 8);
OFFSET(ir_context, slot_meta, 16);
OFFSET(ir_context, edges, 24);
OFFSET(ir_context, l0_dirty, 32);
OFFSET(ir_context, l1_summary, 40);
OFFSET(ir_context, l2_summary, 48);
OFFSET(ir_context, aux_slots, 56);
OFFSET(ir_context, memory_arena, 64);
OFFSET(ir_context, pulse_state, 72);
OFFSET(ir_context, rams, 80);
OFFSET(ir_context, roms, 88);
OFFSET(ir_context, displays, 96);
OFFSET(ir_context, merges, 104);
OFFSET(ir_context, arrivals, 112);
OFFSET(ir_context, arrival_states, 120);
OFFSET(ir_context, clock_gate_positions, 128);
OFFSET(ir_context, key_gate_positions, 136);
OFFSET(ir_context, root_input_slots, 144);
OFFSET(ir_context, root_input_shadow, 152);
OFFSET(ir_context, gate_count, 160);
OFFSET(ir_context, slot_count, 164);
OFFSET(ir_context, l0_words, 168);
OFFSET(ir_context, l1_words, 172);
OFFSET(ir_context, l2_words, 176);
OFFSET(ir_context, clock_gate_count, 180);
OFFSET(ir_context, key_gate_count, 184);
OFFSET(ir_context, root_input_count, 188);
OFFSET(ir_context, has_buzzer, 192);
OFFSET(ir_context, simulation_frame, 196);
OFFSET(ir_context, steps_per_clock_transition, 200);
OFFSET(ir_context, forced_clock_state, 204);
OFFSET(ir_context, last_clock_level, 208);
OFFSET(ir_context, key_mask, 216);
OFFSET(ir_context, last_key_mask, 224);
OFFSET(ir_context, pcg_state, 232);
OFFSET(ir_context, pcg_bool_calls, 240);
OFFSET(ir_context, strict_prng_parity, 248);
OFFSET(ir_context, has_dynamic_unready_cuts, 252);
OFFSET(ir_context, has_arrival_merges, 256);
OFFSET(ir_context, max_steps, 260);
OFFSET(ir_context, steps_done, 264);
OFFSET(ir_context, real_steps, 268);
OFFSET(ir_context, idle_skipped_steps, 272);
OFFSET(ir_context, gate_evaluations, 280);
OFFSET(ir_context, handback_gate_pos, 288);
OFFSET(ir_context, handback_reason, 292);

#endif

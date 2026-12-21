/* Included once per watch representation. All signal effects use the same evaluator. */
static inline void emit_slot(scalar_context *ctx, int32_t slot, uint32_t value, int watch_groups)
{
    if (!watch_groups || ctx->ir.slots[slot] != value) {
        ctx->ir.slots[slot] = value;
        if (watch_groups) INVALIDATE_SLOT(ctx, slot);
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
                if (watch_groups) INVALIDATE_SLOT(ctx, target);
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
            /* Both drivers set a bit unconditionally. With one driver set,
             * floating bits resolve to OR and driven bits use the stock draw.
             * The draw only selects low bits, so high flags still use AND. */
            uint32_t choose_or = 0u - (uint32_t)random_bool(ir);
            uint32_t select_any = (any >> 16) | (choose_or & UINT32_C(0xffff));
            incoming = both | (any & select_any);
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
            if (watch_groups) INVALIDATE_SLOT(ctx, target);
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
#ifdef SPARSE_EFFECTS
            /* Include the release tick after the countdown reaches zero. */
            INVALIDATE_SLOT(ctx, gate.in0);
#endif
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
#ifdef SPARSE_EFFECTS
        /* Address 256 aliases edge history. A write can create a new
         * rising edge even with held inputs. Revisit on the next tick. */
        if (address == 256) INVALIDATE_SLOT(ctx, gate.in0);
#endif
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
            if (watch_groups) INVALIDATE_SLOT(ctx, target);
        }
    }
    /* Only an executed delivery can establish equality after compilation. */
    if (!proven && (tag & NAND_STABLE) != 0) *kind = op.kind + (int32_t)NAND_FANOUT_PROVEN;
}

/* Session policy. The IR host keeps these three counts constant for
 * the lifetime of the compiled topology. A reordering only changes
 * schedule order. Never reinterpret another expert's live watch table.
 * The aggregate width is a cost hint. Only the compiler proves safety. */
#include "session_types.h"

#define DECLARE(engine) \
    uint32_t engine##_dls_scalar_contract(void); \
    uint32_t engine##_dls_scalar_session_contract(void); \
    int32_t engine##_dls_scalar_has_retained_evaluator(void); \
    int32_t engine##_dls_scalar_reorder(scalar_context *); \
    int32_t engine##_dls_scalar_step(scalar_context *); \
    void engine##_dls_scalar_materialize_session(scalar_context *); \
    int32_t engine##_dls_scalar_run_session(scalar_context *, const scalar_command *)
DECLARE(small);
DECLARE(wide);

static inline int use_regions(const scalar_context *ctx)
{
    /* Require one 32-bit mask of connections per side of a compound
     * instance on average before paying for tagged notification. */
    int64_t compounds = (int64_t)ctx->chip_count - ctx->ir.gate_count;
    return compounds > 0 && ctx->edge_count >= compounds * 64;
}

EXPORT uint32_t dls_scalar_contract(void)
{
    uint32_t a = small_dls_scalar_contract();
    uint32_t b = wide_dls_scalar_contract();
    return a == b ? a : 0;
}
EXPORT uint32_t dls_scalar_session_contract(void)
{
    uint32_t a = small_dls_scalar_session_contract();
    uint32_t b = wide_dls_scalar_session_contract();
    return a == b ? a : 0;
}
EXPORT int32_t dls_scalar_has_retained_evaluator(void)
{
    return small_dls_scalar_has_retained_evaluator() && wide_dls_scalar_has_retained_evaluator();
}
EXPORT int32_t dls_scalar_step(scalar_context *ctx)
{
    return use_regions(ctx) ? wide_dls_scalar_step(ctx) : small_dls_scalar_step(ctx);
}
EXPORT int32_t dls_scalar_reorder(scalar_context *ctx)
{
    return use_regions(ctx) ? wide_dls_scalar_reorder(ctx) : small_dls_scalar_reorder(ctx);
}
EXPORT void dls_scalar_materialize_session(scalar_context *ctx)
{
    if (use_regions(ctx)) wide_dls_scalar_materialize_session(ctx);
    else small_dls_scalar_materialize_session(ctx);
}
EXPORT int32_t dls_scalar_run_session(scalar_context *ctx, const scalar_command *command)
{
    return use_regions(ctx) ? wide_dls_scalar_run_session(ctx, command) : small_dls_scalar_run_session(ctx, command);
}

using FluentValidation;

namespace Degen.Api.Filters;

internal sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
    where T : class
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next
    )
    {
        var model = context.Arguments.OfType<T>().FirstOrDefault();
        if (model is null)
        {
            return await next(context).ConfigureAwait(false);
        }

        var result = await validator
            .ValidateAsync(model, context.HttpContext.RequestAborted)
            .ConfigureAwait(false);
        if (result.IsValid)
        {
            return await next(context).ConfigureAwait(false);
        }

        return TypedResults.ValidationProblem(result.ToDictionary());
    }
}

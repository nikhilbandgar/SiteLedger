// Infrastructure/ValidationExtensions.cs
using FluentValidation;

namespace SiteLedger.Api.Infrastructure;

public static class ValidationExtensions
{
    public static async Task<IResult?> ValidateRequestAsync<T>(
        T request, IValidator<T> validator, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(request, ct);
        return result.IsValid ? null : Results.ValidationProblem(result.ToDictionary());
    }
}
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;

namespace InsightHub;

/// <summary>
/// Every failed request returns { "message": "..." }, which the mobile app shows. Validation errors also have an
/// "errors" list with one text per problem.
/// </summary>
public static class ApiErrors
{
    public static IActionResult FromModelState(ActionContext context)
    {
        var errors = Describe(context.ModelState);
        return Invalid(errors.Count > 0 ? errors : ["The request is not valid."]);
    }

    public static BadRequestObjectResult Invalid(IReadOnlyCollection<string> errors) =>
        new(new { message = string.Join(" ", errors), errors });

    /// <summary>For errors without a body, such as a missing token or an unknown route.</summary>
    public static Task WriteMissingBodyAsync(HttpContext context)
    {
        var status = context.Response.StatusCode;
        return context.Response.WriteAsJsonAsync(new
        {
            message = status == StatusCodes.Status401Unauthorized
                ? "Your session has ended. Please sign in again."
                : $"{ReasonPhrases.GetReasonPhrase(status)}."
        });
    }

    private static List<string> Describe(ModelStateDictionary modelState)
    {
        // The texts of the JSON reader contain .NET type names, so only the path is used. An unreadable body also
        // makes the whole parameter "required", which would not help the user.
        var unreadable = modelState.Keys.Where(key => key.StartsWith('$')).ToList();
        if (unreadable.Count > 0)
            return unreadable
                .Select(key => key.Length > 2 ? $"The field '{key[2..]}' is not valid." : "The request is not valid JSON or a field is missing.")
                .ToList();

        return modelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => error.ErrorMessage)
            .Where(message => message.Length > 0)
            .Distinct()
            .ToList();
    }
}

namespace InsightHub.Application;

/// <summary>
/// The request breaks a rule, and the message tells the user why. It has its own type because the database code also
/// throws InvalidOperationException, and those texts must stay in the log.
/// </summary>
public class RequestRejectedException(string message) : Exception(message);

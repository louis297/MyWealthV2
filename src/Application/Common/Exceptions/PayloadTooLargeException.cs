namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The body is longer than the route takes (413). The status is the meaning: no problem code
/// (due-diligence-evidence R16).</summary>
public sealed class PayloadTooLargeException() : Exception("The body is longer than the route takes.");

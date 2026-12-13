namespace MyWealthV2.Application.Common.Exceptions;

/// <summary>The body is not of a content type the route takes (415). The status is the meaning: no problem code
/// (due-diligence-evidence R16).</summary>
public sealed class UnsupportedMediaTypeException() : Exception("The content type is not one the route takes.");

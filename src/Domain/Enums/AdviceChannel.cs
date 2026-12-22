namespace MyWealthV2.Domain.Enums;

/// <summary>Advice-records R25, R32: how advice was given, and how the Customer said what they decided.</summary>
public enum AdviceChannel
{
    InPerson = 0,
    Phone = 1,
    VideoCall = 2,
    Email = 3,
    Post = 4,
    Other = 5
}

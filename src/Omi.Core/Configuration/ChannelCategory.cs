namespace Omi.Core.Configuration;

/// <summary>
/// Classification of an Office Click-to-Run update channel.
/// </summary>
public enum ChannelCategory
{
    /// <summary>Broadly supported Microsoft 365 / Office retail production channel.</summary>
    Production,

    /// <summary>Supported preview / insider channel.</summary>
    Preview,

    /// <summary>Perpetual volume-licensed (LTSC / Office 2019–2024) enterprise channel.</summary>
    PerpetualVL,

    /// <summary>Microsoft internal dogfooding ring.</summary>
    Dogfood,

    /// <summary>Microsoft internal validation ring.</summary>
    Internal
}

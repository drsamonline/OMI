namespace Omi.Core.Models;

/// <summary>
/// Parameters for <see cref="Services.IModifyService.ModifyAsync"/>.
/// </summary>
public sealed record ModifyRequest(
    IReadOnlyList<string>? AddApps = null,
    IReadOnlyList<string>? RemoveApps = null,
    string? Channel = null,
    OptimizationMode Optimize = OptimizationMode.None,
    string? OdtSetupPath = null,
    string? ProxyUrl = null,
    string? OperationId = null,
    bool RequireElevation = true,
    bool DryRun = false);

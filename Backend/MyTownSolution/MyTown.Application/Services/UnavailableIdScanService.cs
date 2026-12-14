using MyTown.Application.DTOs.IdScan;
using MyTown.Application.Ports.InboundPorts;

namespace MyTown.Application.Services;

/// <summary>
/// Registered when Azure Document Intelligence is not configured, so the rest of the API can run without it.
/// </summary>
public sealed class UnavailableIdScanService : IIdScanService
{
    public Task<IdScanResultDto> ExtractIdDataAsync(Stream documentStream, CancellationToken ct) =>
        Task.FromException<IdScanResultDto>(
            new InvalidOperationException("ID document scanning is not configured on this server."));
}

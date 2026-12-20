using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Common;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class SightingReportService : ISightingReportService
{
    private readonly ISightingReportRepository _reportRepository;
    private readonly IAnimalRepository _animalRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SightingReportService(
        ISightingReportRepository reportRepository,
        IAnimalRepository animalRepository,
        IUnitOfWork unitOfWork)
    {
        _reportRepository = reportRepository;
        _animalRepository = animalRepository;
        _unitOfWork       = unitOfWork;
    }

    public async Task<SightingReportDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await GetReportOrThrowAsync(id, cancellationToken);
        return SightingReportMapper.ToDto(entity);
    }

    public async Task<PagedResult<SightingReportDto>> SearchAsync(SightingReportSearchRequest request, CancellationToken cancellationToken = default)
    {
        var filter         = request.ToFilter();
        var (items, total) = await _reportRepository.SearchAsync(filter, cancellationToken);

        return new PagedResult<SightingReportDto>
        {
            Items      = items.Select(SightingReportMapper.ToDto).ToList(),
            TotalCount = total,
            // report the normalized values the query actually used, not the raw request
            Page       = filter.Page,
            PageSize   = filter.PageSize,
        };
    }

    public async Task<SightingReportDto> CreateAsync(CreateSightingReportRequest request, Guid reportedByUserId, CancellationToken cancellationToken = default)
    {
        var animal = await _animalRepository.GetByIdAsync(request.AnimalId, cancellationToken)
            ?? throw new NotFoundException($"Animal with id '{request.AnimalId}' was not found.");

        var entity = SightingReportMapper.ToEntity(request, reportedByUserId);

        // the report and the animal's last-seen date are stored together or not at all
        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _reportRepository.AddAsync(entity, ct);
            await MarkAnimalSeenAsync(animal, entity.ObservedAtUtc, ct);
            return SightingReportMapper.ToDto(entity);
        }, cancellationToken);
    }

    public async Task<SightingReportDto> UpdateAsync(Guid id, UpdateSightingReportRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await GetReportOrThrowAsync(id, cancellationToken);

        var location = SightingReportMapper.ToLocation(
            request.Latitude, request.Longitude, request.Region, request.ForestDistrict);

        try
        {
            entity.UpdateObservation(
                request.ObservedAtUtc,
                location,
                request.Description,
                request.ReportType,
                request.Source);
        }
        catch (InvalidStateTransitionException ex) { throw new ConflictException(ex.Message); }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _reportRepository.UpdateAsync(entity, ct);
            await RefreshLastSeenAsync(entity.AnimalId, ct);
            return SightingReportMapper.ToDto(entity);
        }, cancellationToken);
    }

    public Task<SightingReportDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default) =>
        TransitionStatusAsync(id, r => r.Approve(), refreshLastSeen: false, cancellationToken);

    // a rejected report no longer counts as an observation of the animal
    public Task<SightingReportDto> RejectAsync(Guid id, CancellationToken cancellationToken = default) =>
        TransitionStatusAsync(id, r => r.Reject(), refreshLastSeen: true, cancellationToken);

    public Task<SightingReportDto> ResolveAsync(Guid id, CancellationToken cancellationToken = default) =>
        TransitionStatusAsync(id, r => r.Resolve(), refreshLastSeen: false, cancellationToken);

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await GetReportOrThrowAsync(id, cancellationToken);

        await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _reportRepository.DeleteAsync(entity, ct);
            await RefreshLastSeenAsync(entity.AnimalId, ct);
        }, cancellationToken);
    }

    private async Task<SightingReport> GetReportOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _reportRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Sighting report with id '{id}' was not found.");

    private async Task RefreshLastSeenAsync(Guid animalId, CancellationToken cancellationToken)
    {
        var animal = await _animalRepository.GetByIdAsync(animalId, cancellationToken);
        if (animal is null)
            return;

        var latest = await _reportRepository.GetLatestObservedAtAsync(animalId, cancellationToken);
        if (animal.LastSeenAtUtc == latest)
            return;

        animal.SetLastSeen(latest);
        await _animalRepository.UpdateAsync(animal, cancellationToken);
    }

    // keeps Animal.LastSeenAtUtc in line with its newest report (the seeder sets it the same way)
    private async Task MarkAnimalSeenAsync(Animal animal, DateTime observedAtUtc, CancellationToken cancellationToken)
    {
        if (animal.LastSeenAtUtc is not null && animal.LastSeenAtUtc >= observedAtUtc)
            return;

        animal.SetLastSeen(observedAtUtc);
        await _animalRepository.UpdateAsync(animal, cancellationToken);
    }

    private async Task<SightingReportDto> TransitionStatusAsync(
        Guid id, Action<SightingReport> transition, bool refreshLastSeen, CancellationToken cancellationToken)
    {
        var entity = await GetReportOrThrowAsync(id, cancellationToken);

        try { transition(entity); }
        catch (InvalidStateTransitionException ex) { throw new ConflictException(ex.Message); }

        return await _unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            await _reportRepository.UpdateAsync(entity, ct);
            if (refreshLastSeen)
                await RefreshLastSeenAsync(entity.AnimalId, ct);
            return SightingReportMapper.ToDto(entity);
        }, cancellationToken);
    }
}

using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Queries;
using WildTracker.Domain.Repositories;
using WildTracker.Domain.ValueObjects;

namespace WildTracker.Application.Services;

public class SightingReportService : ISightingReportService
{
    private readonly ISightingReportRepository _reportRepository;
    private readonly IAnimalRepository _animalRepository;

    public SightingReportService(ISightingReportRepository reportRepository, IAnimalRepository animalRepository)
    {
        _reportRepository = reportRepository;
        _animalRepository = animalRepository;
    }

    public async Task<SightingReportDto> GetByIdAsync(Guid id)
    {
        var entity = await _reportRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Sighting report with id '{id}' was not found.");

        return SightingReportMapper.ToDto(entity);
    }

    public async Task<PagedResult<SightingReportDto>> SearchAsync(SightingReportSearchRequest request)
    {
        var filter         = request.ToFilter();
        var (items, total) = await _reportRepository.SearchAsync(filter);

        return new PagedResult<SightingReportDto>
        {
            Items      = items.Select(SightingReportMapper.ToDto).ToList(),
            TotalCount = total,
            // report the normalized values the query actually used, not the raw request
            Page       = filter.Page,
            PageSize   = filter.PageSize,
        };
    }

    public async Task<SightingReportDto> CreateAsync(CreateSightingReportRequest request, Guid reportedByUserId)
    {
        var animal = await _animalRepository.GetByIdAsync(request.AnimalId)
            ?? throw new NotFoundException($"Animal with id '{request.AnimalId}' was not found.");

        var entity = SightingReportMapper.ToEntity(request, reportedByUserId);
        await _reportRepository.AddAsync(entity);
        await MarkAnimalSeenAsync(animal, entity.ObservedAtUtc);
        return SightingReportMapper.ToDto(entity);
    }

    public async Task<SightingReportDto> UpdateAsync(Guid id, UpdateSightingReportRequest request)
    {
        var entity = await _reportRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Sighting report with id '{id}' was not found.");

        var location = new LocationDetails(
            new Coordinates(request.Latitude, request.Longitude),
            request.Region,
            request.ForestDistrict);

        try
        {
            entity.UpdateObservation(
                request.ObservedAtUtc,
                location,
                request.Description,
                request.ReportType,
                request.Source);
        }
        catch (InvalidOperationException ex) { throw new ConflictException(ex.Message); }

        await _reportRepository.UpdateAsync(entity);

        await RefreshLastSeenAsync(entity.AnimalId);

        return SightingReportMapper.ToDto(entity);
    }

    public Task<SightingReportDto> ApproveAsync(Guid id) =>
        TransitionStatusAsync(id, r => r.Approve());

    public async Task<SightingReportDto> RejectAsync(Guid id)
    {
        var dto = await TransitionStatusAsync(id, r => r.Reject());
        await RefreshLastSeenAsync(dto.AnimalId);
        return dto;
    }

    public Task<SightingReportDto> ResolveAsync(Guid id) =>
        TransitionStatusAsync(id, r => r.Resolve());

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _reportRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Sighting report with id '{id}' was not found.");

        await _reportRepository.DeleteAsync(entity);
        await RefreshLastSeenAsync(entity.AnimalId);
    }

    private async Task RefreshLastSeenAsync(Guid animalId)
    {
        var animal = await _animalRepository.GetByIdAsync(animalId);
        if (animal is null)
            return;

        var latest = await _reportRepository.GetLatestObservedAtAsync(animalId);
        if (animal.LastSeenAtUtc == latest)
            return;

        animal.ResetLastSeen(latest);
        await _animalRepository.UpdateAsync(animal);
    }

    // keeps Animal.LastSeenAtUtc in line with its newest report (the seeder sets it the same way)
    private async Task MarkAnimalSeenAsync(Animal animal, DateTime observedAtUtc)
    {
        if (animal.LastSeenAtUtc is not null && animal.LastSeenAtUtc >= observedAtUtc)
            return;

        animal.MarkSeen(observedAtUtc);
        await _animalRepository.UpdateAsync(animal);
    }

    private async Task<SightingReportDto> TransitionStatusAsync(Guid id, Action<SightingReport> transition)
    {
        var entity = await _reportRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Sighting report with id '{id}' was not found.");

        try { transition(entity); }
        catch (InvalidOperationException ex) { throw new ConflictException(ex.Message); }

        await _reportRepository.UpdateAsync(entity);
        return SightingReportMapper.ToDto(entity);
    }
}

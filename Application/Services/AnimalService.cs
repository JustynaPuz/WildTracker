using WildTracker.Application.Exceptions;
using WildTracker.Application.Interfaces;
using WildTracker.Application.Mappers;
using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Queries;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class AnimalService : IAnimalService
{
    private readonly IAnimalRepository _animalRepository;
    private readonly ISightingReportRepository _reportRepository;

    public AnimalService(IAnimalRepository animalRepository, ISightingReportRepository reportRepository)
    {
        _animalRepository = animalRepository;
        _reportRepository = reportRepository;
    }

    public async Task<AnimalDto> GetByIdAsync(Guid id)
    {
        var entity = await _animalRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        return AnimalMapper.ToDto(entity);
    }

    public async Task<IReadOnlyList<AnimalDto>> GetAllAsync()
    {
        var animals = await _animalRepository.GetAllAsync();
        return animals.Select(AnimalMapper.ToDto).ToList();
    }

    public async Task<PagedResult<AnimalDto>> SearchAsync(AnimalSearchRequest request)
    {
        var filter         = request.ToFilter();
        var (items, total) = await _animalRepository.SearchAsync(filter);

        return new PagedResult<AnimalDto>
        {
            Items      = items.Select(AnimalMapper.ToDto).ToList(),
            TotalCount = total,
            // report the normalized values the query actually used, not the raw request
            Page       = filter.Page,
            PageSize   = filter.PageSize,
        };
    }

    public async Task<IReadOnlyList<MovementPointDto>> GetMovementAsync(Guid id, int limit)
    {
        _ = await _animalRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        var (reports, _) = await _reportRepository.SearchAsync(new SightingReportFilter
        {
            AnimalId = id,
            ExcludeRejected = true,
            Page     = 1,
            // the filter caps the page size anyway, so clamp to the same limit to keep the code honest
            PageSize = Math.Clamp(limit, 1, Paging.MaxPageSize),
        });

        return reports.Select(SightingReportMapper.ToMovementPointDto).ToList();
    }

    public async Task<AnimalDto> CreateAsync(CreateAnimalRequest request)
    {
        // the entity trims the identifier, so the uniqueness check has to compare the trimmed value too
        var identifier = request.Identifier.Trim();
        if (await _animalRepository.ExistsByIdentifierAsync(identifier))
            throw new ConflictException($"An animal with identifier '{identifier}' already exists.");

        var entity = AnimalMapper.ToEntity(request);
        await _animalRepository.AddAsync(entity);
        return AnimalMapper.ToDto(entity);
    }

    public async Task<AnimalDto> UpdateAsync(Guid id, UpdateAnimalRequest request)
    {
        var entity = await _animalRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        entity.UpdateDetails(request.Name, request.Species, request.HealthStatus, request.Description);
        await _animalRepository.UpdateAsync(entity);
        return AnimalMapper.ToDto(entity);
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _animalRepository.GetByIdAsync(id)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        // reports point at the animal, deleting it would leave them without one
        var (_, reportCount) = await _reportRepository.SearchAsync(new SightingReportFilter { AnimalId = id, PageSize = 1 });
        if (reportCount > 0)
            throw new ConflictException(
                $"Animal '{entity.Identifier}' has {reportCount} sighting report(s). Delete the reports first.");

        await _animalRepository.DeleteAsync(entity);
    }
}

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

    public async Task<AnimalDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _animalRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        return AnimalMapper.ToDto(entity);
    }

    public async Task<IReadOnlyList<AnimalDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var animals = await _animalRepository.GetAllAsync(cancellationToken);
        return animals.Select(AnimalMapper.ToDto).ToList();
    }

    public async Task<PagedResult<AnimalDto>> SearchAsync(AnimalSearchRequest request, CancellationToken cancellationToken = default)
    {
        var filter         = request.ToFilter();
        var (items, total) = await _animalRepository.SearchAsync(filter, cancellationToken);

        return new PagedResult<AnimalDto>
        {
            Items      = items.Select(AnimalMapper.ToDto).ToList(),
            TotalCount = total,
            // report the normalized values the query actually used, not the raw request
            Page       = filter.Page,
            PageSize   = filter.PageSize,
        };
    }

    public async Task<IReadOnlyList<MovementPointDto>> GetMovementAsync(Guid id, int limit, CancellationToken cancellationToken = default)
    {
        _ = await _animalRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        // the repository caps nothing itself, so clamp to the same limit the paged queries use
        var reports = await _reportRepository.GetLatestByAnimalAsync(
            id, Math.Clamp(limit, 1, Paging.MaxPageSize), cancellationToken);

        return reports.Select(SightingReportMapper.ToMovementPointDto).ToList();
    }

    public async Task<AnimalDto> CreateAsync(CreateAnimalRequest request, CancellationToken cancellationToken = default)
    {
        // the entity trims the identifier, so the uniqueness check has to compare the trimmed value too
        var identifier = request.Identifier.Trim();
        if (await _animalRepository.ExistsByIdentifierAsync(identifier, cancellationToken))
            throw new ConflictException($"An animal with identifier '{identifier}' already exists.");

        var entity = AnimalMapper.ToEntity(request);
        await _animalRepository.AddAsync(entity, cancellationToken);
        return AnimalMapper.ToDto(entity);
    }

    public async Task<AnimalDto> UpdateAsync(Guid id, UpdateAnimalRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await _animalRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        entity.UpdateDetails(request.Name, request.Species, request.HealthStatus, request.Description);
        await _animalRepository.UpdateAsync(entity, cancellationToken);
        return AnimalMapper.ToDto(entity);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _animalRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Animal with id '{id}' was not found.");

        // friendly message first; the foreign key in the database is what actually guarantees it
        var reportCount = await _reportRepository.CountByAnimalAsync(id, cancellationToken);
        if (reportCount > 0)
            throw new ConflictException(
                $"Animal '{entity.Identifier}' has {reportCount} sighting report(s). Delete the reports first.");

        await _animalRepository.DeleteAsync(entity, cancellationToken);
    }
}

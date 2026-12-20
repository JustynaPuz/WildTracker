using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Application.Interfaces;

public interface IAnimalService
{
    Task<AnimalDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AnimalDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<AnimalDto>> SearchAsync(AnimalSearchRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MovementPointDto>> GetMovementAsync(Guid id, int limit, CancellationToken cancellationToken = default);
    Task<AnimalDto> CreateAsync(CreateAnimalRequest request, CancellationToken cancellationToken = default);
    Task<AnimalDto> UpdateAsync(Guid id, UpdateAnimalRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

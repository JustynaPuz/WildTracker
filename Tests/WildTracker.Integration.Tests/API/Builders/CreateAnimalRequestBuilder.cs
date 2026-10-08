using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.API.Builders;

public sealed class CreateAnimalRequestBuilder
{
    private string _identifier = Unique.AnimalIdentifier();
    private string _name = "Integration Test Wolf";
    private Species _species = Species.Wolf;
    private AnimalHealthStatus _healthStatus = AnimalHealthStatus.Healthy;
    private string? _description = null;

    public CreateAnimalRequestBuilder WithIdentifier(string id)              { _identifier = id;   return this; }
    public CreateAnimalRequestBuilder WithName(string name)                  { _name = name;       return this; }
    public CreateAnimalRequestBuilder WithSpecies(Species s)                 { _species = s;       return this; }
    public CreateAnimalRequestBuilder WithHealthStatus(AnimalHealthStatus h) { _healthStatus = h;  return this; }
    public CreateAnimalRequestBuilder WithDescription(string? d)             { _description = d;   return this; }

    public CreateAnimalRequest Build() => new()
    {
        Identifier   = _identifier,
        Name         = _name,
        Species      = _species,
        HealthStatus = _healthStatus,
        Description  = _description,
    };
}

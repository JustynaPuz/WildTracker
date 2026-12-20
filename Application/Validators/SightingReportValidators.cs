using FluentValidation;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Common;

namespace WildTracker.Application.Validators;

public class CreateSightingReportValidator : AbstractValidator<CreateSightingReportRequest>
{
    public CreateSightingReportValidator(TimeProvider? timeProvider = null)
    {
        var clock = timeProvider ?? TimeProvider.System;
        RuleFor(x => x.AnimalId).NotEmpty();
        // the clock is read at validation time; the value is normalized the same way the entity does it
        RuleFor(x => x.ObservedAtUtc).NotEmpty().Must(observed => UtcDateTime.Normalize(observed) <= clock.GetUtcNow().UtcDateTime)
            .WithMessage("'{PropertyName}' must not be in the future.");
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Region).MaximumLength(100);
        RuleFor(x => x.ForestDistrict).MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

public class UpdateSightingReportValidator : AbstractValidator<UpdateSightingReportRequest>
{
    public UpdateSightingReportValidator(TimeProvider? timeProvider = null)
    {
        var clock = timeProvider ?? TimeProvider.System;
        RuleFor(x => x.ObservedAtUtc).NotEmpty().Must(observed => UtcDateTime.Normalize(observed) <= clock.GetUtcNow().UtcDateTime)
            .WithMessage("'{PropertyName}' must not be in the future.");
        RuleFor(x => x.ReportType).IsInEnum();
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.Region).MaximumLength(100);
        RuleFor(x => x.ForestDistrict).MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(2000);
    }
}

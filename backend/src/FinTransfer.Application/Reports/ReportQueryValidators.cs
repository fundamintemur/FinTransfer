using FluentValidation;

namespace FinTransfer.Application.Reports;

public sealed class ReportQueryValidator : AbstractValidator<ReportQuery>
{
    public ReportQueryValidator()
    {
        RuleFor(query => query)
            .Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç, bitişten sonra olamaz.");
    }
}

public sealed class PeriodReportQuery : ReportQuery;

public sealed class PeriodQueryValidator : AbstractValidator<PeriodReportQuery>
{
    public PeriodQueryValidator()
    {
        RuleFor(query => query)
            .Must(query => query.From is null || query.To is null || query.From <= query.To)
            .WithMessage("Başlangıç, bitişten sonra olamaz.");
        RuleFor(query => query.Granularity)
            .Must(value => value is "day" or "week" or "month")
            .WithMessage("Dönem day, week veya month olmalıdır.");
    }
}

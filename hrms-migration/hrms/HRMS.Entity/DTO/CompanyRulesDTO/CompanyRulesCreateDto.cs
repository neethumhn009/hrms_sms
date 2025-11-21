using HRMS.Entity.Common.Enum;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

public class CompanyRulesCreateDto : IValidatableObject
{
    public int SchoolId { get; set; }
    public Guid AdminId { get; set; }

    [MaxLength(25)] public string LeaveName { get; set; }
    [MaxLength(1000)] public string Description { get; set; }

    public int? Days { get; set; }
    public int? MaximumLeavesAllowedInMonth { get; set; }
    public int? ContinuousLeavesAllowed { get; set; }

    public bool? WeekendsBWLeave { get; set; } = false;
    public bool? HolidaysBWLeave { get; set; } = false;

    public bool CreditableAccrual { get; set; } = false;
    public AccrualFrequency AccrualFrequency { get; set; } = AccrualFrequency.None;
    public AccrualPeriod AccrualPeriod { get; set; } = AccrualPeriod.None;

    public bool? AllowedUnderProbation { get; set; } = false;
    public bool? AllowedUnderNoticePeriod { get; set; } = false;

    public bool? CarryForwardEnabled { get; set; } = false;
    public ApplyLeavesForNextYearTillMonth ApplyLeavesForNextYearTill { get; set; } = ApplyLeavesForNextYearTillMonth.None;

    public bool? LeaveEncashEnabled { get; set; } = false;
    public bool? AllLeaveEncashable { get; set; } = false;
    public int? MaxLeaveEncashable { get; set; }

    public bool? DutyLeave { get; set; } = false;
    public bool? LossOfPay { get; set; } = false;
    public bool? CompensatoryLeave { get; set; } = false;

    public decimal? CompensatoryPoint { get; set; } = 0.0m;

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {

        int selected =
            (DutyLeave == true ? 1 : 0) +
            (LossOfPay == true ? 1 : 0) +
            (CompensatoryLeave == true ? 1 : 0);

        if (selected > 1)
            yield return new ValidationResult(
                "Select only one leave type: Duty Leave, Loss Of Pay, or Compensatory Leave.",
                new[] { nameof(DutyLeave), nameof(LossOfPay), nameof(CompensatoryLeave) });


        if (string.IsNullOrWhiteSpace(LeaveName))
            yield return new ValidationResult("LeaveName is required.", new[] { nameof(LeaveName) });

        if (string.IsNullOrWhiteSpace(Description))
            yield return new ValidationResult("Description is required.", new[] { nameof(Description) });

        if (LeaveEncashEnabled == true)
        {
            if (Days is int d && MaxLeaveEncashable is int m && m > d)
                yield return new ValidationResult("MaxLeaveEncashable cannot exceed Days.", new[] { nameof(MaxLeaveEncashable), nameof(Days) });
        }

        if (MaximumLeavesAllowedInMonth is int mm && Days is int dd && mm > dd)
            yield return new ValidationResult("MaximumLeavesAllowedInMonth cannot exceed Days.", new[] { nameof(MaximumLeavesAllowedInMonth), nameof(Days) });

        if (ContinuousLeavesAllowed is int cl && Days is int d2 && cl > d2)
            yield return new ValidationResult("ContinuousLeavesAllowed cannot exceed Days.", new[] { nameof(ContinuousLeavesAllowed), nameof(Days) });

        if (CreditableAccrual)
        {
            if (AccrualFrequency == AccrualFrequency.None)
                yield return new ValidationResult("Select an AccrualFrequency when CreditableAccrual is enabled.", new[] { nameof(AccrualFrequency) });

            if (AccrualPeriod == AccrualPeriod.None)
                yield return new ValidationResult("Select an AccrualPeriod when CreditableAccrual is enabled.", new[] { nameof(AccrualPeriod) });
        }
        else
        {
            if (AccrualFrequency != AccrualFrequency.None || AccrualPeriod != AccrualPeriod.None)
                yield return new ValidationResult("Accrual options must be None when CreditableAccrual is disabled.",
                    new[] { nameof(CreditableAccrual), nameof(AccrualFrequency), nameof(AccrualPeriod) });
        }

        if (CarryForwardEnabled != true && ApplyLeavesForNextYearTill != ApplyLeavesForNextYearTillMonth.None)
            yield return new ValidationResult("ApplyLeavesForNextYearTill requires CarryForwardEnabled to be true.",
                new[] { nameof(CarryForwardEnabled), nameof(ApplyLeavesForNextYearTill) });
    }
}


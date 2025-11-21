using HRMS.Entity.Common.Enum;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;


public class CompanyRulesDto : IValidatableObject
{
    [Key] public int Id { get; set; }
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
    public ApplyLeavesForNextYearTillMonth ApplyLeavesForNextYearTill { get; set; } = ApplyLeavesForNextYearTillMonth.None;

    public bool? LeaveEncashEnabled { get; set; } = false;
    public bool? AllLeaveEncashable { get; set; } = false;
    [MaxLength(100)] public int? MaxLeaveEncashable { get; set; }
    public bool? CarryForwardEnabled { get; set; } = false;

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
                yield return new ValidationResult("MaxLeaveEncashable cannot exceed total annual Days.",
                    new[] { nameof(MaxLeaveEncashable), nameof(Days) });
        }

        if (MaximumLeavesAllowedInMonth is int mm && Days is int dd && mm > dd)
            yield return new ValidationResult("MaximumLeavesAllowedInMonth cannot exceed annual Days.",
                new[] { nameof(MaximumLeavesAllowedInMonth), nameof(Days) });

        if (ContinuousLeavesAllowed is int cl && Days is int d2 && cl > d2)
            yield return new ValidationResult("ContinuousLeavesAllowed cannot exceed annual Days.",
                new[] { nameof(ContinuousLeavesAllowed), nameof(Days) });

        if (CreditableAccrual)
        {
            if (AccrualFrequency == AccrualFrequency.None)
                yield return new ValidationResult("Select an AccrualFrequency when CreditableAccrual is enabled.",
                    new[] { nameof(AccrualFrequency) });

            if (AccrualPeriod == AccrualPeriod.None)
                yield return new ValidationResult("Select an AccrualPeriod when CreditableAccrual is enabled.",
                    new[] { nameof(AccrualPeriod) });
        }
        else
        {
            // If accrual is disabled, reset these so UI/DB don't carry accidental values.
            if (AccrualFrequency != AccrualFrequency.None || AccrualPeriod != AccrualPeriod.None)
                yield return new ValidationResult("Accrual options must be None when CreditableAccrual is disabled.",
                    new[] { nameof(CreditableAccrual), nameof(AccrualFrequency), nameof(AccrualPeriod) });
        }

        if (CarryForwardEnabled != true && ApplyLeavesForNextYearTill != ApplyLeavesForNextYearTillMonth.None)
            yield return new ValidationResult("ApplyLeavesForNextYearTill requires CarryForwardEnabled to be true.",
                new[] { nameof(CarryForwardEnabled), nameof(ApplyLeavesForNextYearTill) });
    }
}

/* ---------- New DTOs for leave validation flow ---------- */
public sealed class LeaveValidationRequestDto
{
    public Guid UserId { get; set; }
    public int RuleId { get; set; }
    public DateTime FromDate { get; set; } // inclusive
    public DateTime ToDate { get; set; }   // inclusive

    // Context for accrual/carry-forward logic
    public DateTime RuleAssignedOn { get; set; } // first assignment month boundary
    public int CurrentMonthApprovedCount { get; set; } // already approved in the month
    public int LongestApprovedContinuousStreakInMonth { get; set; } // for continuous cap checks
}

public sealed class LeaveValidationResultDto
{
    public int RawRequestedDays { get; set; }      // calendar days inclusive
    public int DaysDeducted { get; set; }          // after BW weekend/holiday logic
    public int WeekendDaysIncluded { get; set; }   // extra counted because of WeekendsBWLeave
    public int HolidayDaysIncluded { get; set; }   // extra counted because of HolidaysBWLeave
    public bool IsUnderProbationBlocked { get; set; }
    public bool IsUnderNoticePeriodBlocked { get; set; }
    public string Message { get; set; } = "";
    public Dictionary<string, string[]> Warnings { get; set; } = new();
}

/* ---------- Small Holiday DTO for SMS response ---------- */
public sealed class HolidayDto
{
    public DateTime Date { get; set; }
}
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.Common.Validation
{
    /// <summary>
    /// Validates resignation date sequence: ResignationDate <= LastWorkingDay <= ActualLastWorkingDay
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public class ResignationDateSequenceAttribute : ValidationAttribute
    {
        public override bool IsValid(object? value)
        {
            return true; // Individual property validation is handled in IsValid method with context
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value == null)
                return ValidationResult.Success;

            var instance = validationContext.ObjectInstance;
            var instanceType = instance.GetType();

            // Get property values using reflection
            var resignationDateProp = instanceType.GetProperty("ResignationDate");
            var lastWorkingDayProp = instanceType.GetProperty("LastWorkingDay");
            var actualLastWorkingDayProp = instanceType.GetProperty("ActualLastWorkingDay");

            if (resignationDateProp == null || lastWorkingDayProp == null || actualLastWorkingDayProp == null)
                return ValidationResult.Success; // Skip validation if properties don't exist

            var resignationDate = resignationDateProp.GetValue(instance) as DateTime?;
            var lastWorkingDay = lastWorkingDayProp.GetValue(instance) as DateTime?;
            var actualLastWorkingDay = actualLastWorkingDayProp.GetValue(instance) as DateTime?;

            if (!resignationDate.HasValue || !lastWorkingDay.HasValue || !actualLastWorkingDay.HasValue)
                return ValidationResult.Success; // Skip if any date is null

            // Validate sequence: ResignationDate <= LastWorkingDay <= ActualLastWorkingDay
            if (resignationDate.Value.Date > lastWorkingDay.Value.Date)
            {
                return new ValidationResult(
                    "Last working day cannot be earlier than resignation date",
                    new[] { validationContext.MemberName ?? "LastWorkingDay" });
            }

            if (lastWorkingDay.Value.Date > actualLastWorkingDay.Value.Date)
            {
                return new ValidationResult(
                    "Actual last working day cannot be earlier than last working day",
                    new[] { validationContext.MemberName ?? "ActualLastWorkingDay" });
            }

            if (resignationDate.Value.Date > actualLastWorkingDay.Value.Date)
            {
                return new ValidationResult(
                    "Actual last working day cannot be earlier than resignation date",
                    new[] { validationContext.MemberName ?? "ActualLastWorkingDay" });
            }

            return ValidationResult.Success;
        }
    }
}
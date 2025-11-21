using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.Common.Validation
{
    /// <summary>
    /// Validates that a date falls within a reasonable range (not too far in past or future)
    /// </summary>
    public class DateRangeValidationAttribute : ValidationAttribute
    {
        private readonly int _yearsInPast;
        private readonly int _yearsInFuture;

        public DateRangeValidationAttribute(int yearsInPast = 5, int yearsInFuture = 2)
        {
            _yearsInPast = yearsInPast;
            _yearsInFuture = yearsInFuture;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value == null)
                return ValidationResult.Success;

            if (value is not DateTime date)
                return new ValidationResult("Invalid date format");

            var minDate = DateTime.Today.AddYears(-_yearsInPast);
            var maxDate = DateTime.Today.AddYears(_yearsInFuture);

            if (date.Date < minDate)
                return new ValidationResult($"Date cannot be more than {_yearsInPast} years in the past");

            if (date.Date > maxDate)
                return new ValidationResult($"Date cannot be more than {_yearsInFuture} years in the future");

            return ValidationResult.Success;
        }
    }
}
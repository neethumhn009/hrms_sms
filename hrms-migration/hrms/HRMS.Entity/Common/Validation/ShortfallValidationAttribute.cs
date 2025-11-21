using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.Common.Validation
{
    /// <summary>
    /// Validates that shortfall is not greater than notice period
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public class ShortfallValidationAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value == null)
                return ValidationResult.Success; // Shortfall is optional

            if (value is not int shortfall)
                return new ValidationResult("Shortfall must be a valid number");

            var instance = validationContext.ObjectInstance;
            var instanceType = instance.GetType();

            // Get notice period property
            var noticePeriodProp = instanceType.GetProperty("NoticePeriod");
            if (noticePeriodProp == null)
                return ValidationResult.Success;

            var noticePeriodValue = noticePeriodProp.GetValue(instance);
            
            // Try to get notice period as integer
            if (!TryGetIntValue(noticePeriodValue, out int noticePeriod))
            {
                return ValidationResult.Success; // Skip validation if notice period cannot be parsed
            }

            if (shortfall > noticePeriod)
            {
                return new ValidationResult(
                    $"Shortfall ({shortfall} days) cannot be greater than notice period ({noticePeriod} days)",
                    new[] { validationContext.MemberName ?? "Shortfall" });
            }

            return ValidationResult.Success;
        }

        private static bool TryGetIntValue(object? value, out int result)
        {
            result = 0;
            
            if (value is int intValue)
            {
                result = intValue;
                return true;
            }
            
            // Handle nullable int without pattern matching
            if (value != null && value.GetType() == typeof(int?))
            {
                var nullableInt = (int?)value;
                if (nullableInt.HasValue)
                {
                    result = nullableInt.Value;
                    return true;
                }
            }
            
            return false;
        }
    }
}
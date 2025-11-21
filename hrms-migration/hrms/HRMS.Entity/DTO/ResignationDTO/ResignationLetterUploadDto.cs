using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace HRMS.Entity.DTO.ResignationDTO
{
    // Used only for multipart/form-data upload of the letter file
    public class ResignationLetterUploadDto
    {
        // match the exact form field name you asked for
        [Required]
        public IFormFile uploadresigletter { get; set; } = default!;
    }
}

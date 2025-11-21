using Microsoft.AspNetCore.Http;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public class CertificationUpdateDto
    {
        public CourseType CourseType { get; set; }
        public string CertificationTitle { get; set; }
        public IFormFile? NewFile { get; set; }   // optional replacement file
    }
}
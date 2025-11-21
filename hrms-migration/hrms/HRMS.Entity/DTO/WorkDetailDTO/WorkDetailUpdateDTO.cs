using Microsoft.AspNetCore.Http;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public class WorkDetailUpdateDTO
    {
        public string CompanyName { get; set; }
        public string? Description { get; set; }
        public WorkDocumentType DocumentType { get; set; }
        public IFormFile? NewFile { get; set; }   // optional replacement file
    }
}
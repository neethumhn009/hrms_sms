using System;
using Microsoft.AspNetCore.Http;
using HRMS.Entity.Models;

namespace HRMS.Entity.DTO
{
    public class WorkDetailCreateDTO
    {
        public Guid UserId { get; set; }
        public string CompanyName { get; set; }
        public string? Description { get; set; }
        public WorkDocumentType DocumentType { get; set; }
        public IFormFile File { get; set; }
    }
}
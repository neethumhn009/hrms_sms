using System;
using Microsoft.AspNetCore.Http;
using HRMS.Entity.Models;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO
{
    // multipart/form-data for create (UploadedBy removed)
    public class CertificationCreateDto
    {
        public Guid UserId { get; set; }

        [Required(ErrorMessage = "Course Type is required.")]
        public CourseType CourseType { get; set; }

        [Required(ErrorMessage = "Certification Title is required.")]
        [StringLength(150, ErrorMessage = "Certification Title cannot exceed 150 characters.")]
        public string CertificationTitle { get; set; }

        [Required(ErrorMessage = "Receipt Upload is required.")]
        public IFormFile File { get; set; }
    }
}
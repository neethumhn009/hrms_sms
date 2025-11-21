using System;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace HRMS.Entity.DTO
{
    public class IdProofCreateDto
    {
        public Guid UserId { get; set; }
        public string DocumentType { get; set; }
        public string DocumentNumber { get; set; }

        public bool UseAsPhotoId { get; set; }
        public bool UseAsDateOfBirthProof { get; set; }
        public bool UseAsCurrentAddressProof { get; set; }
        public bool UseAsPermanentAddressProof { get; set; }

        public IFormFile Image { get; set; } // required
    }
}
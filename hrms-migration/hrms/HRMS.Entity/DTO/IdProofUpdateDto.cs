using System;
using Microsoft.AspNetCore.Http;

namespace HRMS.Entity.DTO
{
    // Used for PUT (multipart/form-data). NewImage is optional.
    public class IdProofUpdateDto
    {
        public string DocumentType { get; set; }
        public string DocumentNumber { get; set; }

        public bool UseAsPhotoId { get; set; }
        public bool UseAsDateOfBirthProof { get; set; }
        public bool UseAsCurrentAddressProof { get; set; }
        public bool UseAsPermanentAddressProof { get; set; }

        // Optional replacement file
        public IFormFile? NewImage { get; set; }
    }
}
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("RegisteredAddress", Schema = "HRMS")]

    public class RegisteredAddress
    {
        [Key]
        public int Id { get; set; }
        public int? AdminId { get; set; }
        [MaxLength(150)]
        public string? RegOfficeAddress { get; set; }
        public int? RegPinCode { get; set; }
        [MaxLength(40)]
        public string? RegDistrict { get; set; }
        [MaxLength(40)]
        public string? RegState { get; set; }
        [MaxLength(40)]
        public string? RegCountry { get; set; }
    }
}

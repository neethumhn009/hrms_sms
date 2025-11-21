using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("MyProfiles", Schema = "HRMS")]
    public class MyProfile
    {
        [Key]
        public int Id { get; set; }
        [MaxLength(50)]
        public string? BloodGroup { get; set; }
        [MaxLength(40)]
        public MaritalStatus? Marital { get; set; }
        public string? Image { get; set; }
        [MaxLength(50)]
        [EmailAddress]
        public string? OffEmail { get; set; }
        [MaxLength(20)]
        public string? AltPhone { get; set; }
        [MaxLength(300)]
        public string? Address { get; set; }
        [MaxLength(300)]
        public string? PerAddress { get; set; }
        [MaxLength(50)]
        public string? HouseType { get; set; }
        [MaxLength(50)]
        public string? CrntResidenceDate { get; set; }
        [MaxLength(50)]
        public string? CrntCityDate { get; set; }
        public Guid? UserId { get; set; }

    }
    public enum MaritalStatus
    {
        Single,
        Married,
        Divorced,
        Widowed
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("CorporateAddress", Schema = "HRMS")]
    public class CorporateAddress
    {
        [Key]
        public int Id { get; set; }
        public int? AdminId { get; set; }
        [MaxLength(150)]
        public string? CorpOfficeAddress { get; set; }
        public int? CorpPinCode { get; set; }
        [MaxLength(40)]
        public string? CorpDistrict { get; set; }
        [MaxLength(40)]
        public string? CorpState { get; set; }
        [MaxLength(40)]
        public string? CorpCountry { get; set; }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.Models
{
    [Table("Proofs", Schema = "HRMS")]
    public class Proof
    {
        [Key]
        public int Id { get; set; }
        [MaxLength(50)]
        public string? ProofName { get; set; }
        public int? AdminId { get; set; }
    }
}

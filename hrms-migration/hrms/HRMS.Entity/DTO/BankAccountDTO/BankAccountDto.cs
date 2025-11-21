using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HRMS.Entity.DTO.BankAccountDTO
{
    public class BankAccountDto
    {
        public int Id { get; set; }
    public Guid? UserId { get; set; }

        public string AccountHolderName { get; set; }
        public string AccountNumber { get; set; }
        public string BankName { get; set; }
        public string BranchName { get; set; }
        public string IfscCode { get; set; }
        public string? City { get; set; }
        public string? EsiNumber { get; set; }
        public string? PfNumber { get; set; }
    }
}

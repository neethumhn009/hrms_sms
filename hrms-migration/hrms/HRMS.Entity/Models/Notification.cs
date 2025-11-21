using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

//namespace HRMS.Entity.Models
//{
//    
//    public class Notification
//    {
//        public int Id { get; set; }
//        public string Message { get; set; } = string.Empty;
//        public DateTime CreatedAt { get; set; } 
//        public bool IsRead { get; set; } = false;
//        public string UserId { get; set; }
//    }
//}

namespace HRMS.Entity.Models
{
    [Table("Notification", Schema = "HRMS")]
    public class Notification
    {
        public int Id { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool IsRead { get; set; } = false;
        public string UserId { get; set; }
    }
}
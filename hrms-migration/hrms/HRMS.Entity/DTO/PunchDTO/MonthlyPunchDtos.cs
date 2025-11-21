using HRMS.Entity.Common.Enum;
using HRMS.Entity.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

public class MonthlyPunchDayDto
{
    public DateTime Date { get; set; }
    public PunchStatus Status { get; set; }           // A, AN, P, WO, H, L, HL, ...
    public DateTime? FirstClockInTime { get; set; }
    public DateTime? FirstClockOutTime { get; set; }
    public DateTime? SecondClockInTime { get; set; }
    public DateTime? SecondClockOutTime { get; set; }
    public int PunchInCount { get; set; }
    public int PunchOutCount { get; set; }
    public string? IpAddress { get; set; }
    public WfhOrWfo? WfhOrWfo { get; set; }
}

public class MonthlyPunchReportDto
{
    public Guid UserId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }

    // Totals
    public int Present { get; set; }
    public int Absent { get; set; }
    public int Anomaly { get; set; }
    public int WeeklyOff { get; set; }
    public int Holiday { get; set; }
    public int LeaveFull { get; set; }
    public int LeaveHalf { get; set; }

    public List<MonthlyPunchDayDto> Days { get; set; } = new();
}


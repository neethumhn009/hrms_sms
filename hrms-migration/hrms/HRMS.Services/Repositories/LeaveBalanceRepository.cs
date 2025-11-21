using HRMS.API.DTOs;
using HRMS.Entity.Models;
using Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace HRMS.Entity.Repositories
{
    public class LeaveBalanceRepository : ILeaveBalanceRepository
    {
        private readonly ApplicationDbContext _context;
        public LeaveBalanceRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        //public IEnumerable<LeaveBalanceDto> GetLeaveBalances(Guid adminId, string? query, int pageNumber, int pageSize, out int totalCount)
        //{
        //    var users = _context.Users
        //        .Where(u => u.AdminId == adminId || u.Id == adminId);

        //    if (!string.IsNullOrWhiteSpace(query))
        //    {
        //        users = users.Where(u =>
        //            (u.EmpId != null && u.EmpId.Contains(query)) ||
        //            (u.UserName != null && u.UserName.Contains(query)));
        //    }

        //    totalCount = users.Count();

        //    users = users
        //        .OrderBy(u => u.EmpId)
        //        .Skip((pageNumber - 1) * pageSize)
        //        .Take(pageSize);

        //    var leaveBalances = new List<LeaveBalanceDto>();

        //    foreach (var user in users)
        //    {
        //        // Get AssignRule IDs for this user
        //        var assignRuleIds = _context.AssignRules
        //            .Where(ar => ar.UserId == user.Id)
        //            .Select(ar => ar.Id)
        //            .ToList();

        //        var assignRuleCompanyRules = _context.AssignRuleCompanyRules
        //            .Where(arcr => assignRuleIds.Contains(arcr.AssignRuleId))
        //            .ToList();

        //        var leaveBalanceMap = new Dictionary<string, decimal>();

        //        foreach (var arcr in assignRuleCompanyRules)
        //        {
        //            var leaveName = _context.CompanyRules
        //                .Where(cr => cr.Id == arcr.CompanyRulesId)
        //                .Select(cr => cr.LeaveName)
        //                .FirstOrDefault() ?? "";

        //            if (!string.IsNullOrEmpty(leaveName))
        //            {
        //                if (decimal.TryParse(arcr.LeaveBalance, out var balance))
        //                {
        //                    leaveBalanceMap[leaveName] = balance;
        //                }
        //            }
        //        }
        //    }

        //    return leaveBalances;
        //}
    }
}
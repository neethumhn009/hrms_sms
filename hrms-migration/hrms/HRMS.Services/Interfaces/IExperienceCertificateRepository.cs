using System;
using System.Collections.Generic;
using HRMS.Entity.Models;

namespace HRMS.Entity.Repositories
{
    public interface IExperienceCertificateRepository
    {
        IEnumerable<ExperienceCertificate> GetAll();
        ExperienceCertificate GetById(int id);
        void Add(ExperienceCertificate certificate);
        void Update(ExperienceCertificate certificate);
        void Delete(int id);
    }
}
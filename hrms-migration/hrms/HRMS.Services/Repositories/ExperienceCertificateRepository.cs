using System.Collections.Generic;
using System.Linq;
using HRMS.Entity.Models;

namespace HRMS.Entity.Repositories
{
    public class ExperienceCertificateRepository : IExperienceCertificateRepository
    {
        private readonly ApplicationDbContext _context;
        public ExperienceCertificateRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public IEnumerable<ExperienceCertificate> GetAll()
        {
            return _context.ExperienceCertificates.ToList();
        }

        public ExperienceCertificate GetById(int id)
        {
            return _context.ExperienceCertificates.FirstOrDefault(x => x.Id == id);
        }

        public void Add(ExperienceCertificate certificate)
        {
            _context.ExperienceCertificates.Add(certificate);
            _context.SaveChanges();
        }

        public void Update(ExperienceCertificate certificate)
        {
            _context.ExperienceCertificates.Update(certificate);
            _context.SaveChanges();
        }

        public void Delete(int id)
        {
            var entity = _context.ExperienceCertificates.FirstOrDefault(x => x.Id == id);
            if (entity != null)
            {
                _context.ExperienceCertificates.Remove(entity);
                _context.SaveChanges();
            }
        }
    }
}
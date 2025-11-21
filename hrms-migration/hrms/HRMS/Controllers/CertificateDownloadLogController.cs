using Microsoft.AspNetCore.Mvc;
using HRMS.Services.Interfaces;
using HRMS.Entity.Models;
using HRMS.Entity.DTO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HRMS.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CertificateDownloadLogController : ControllerBase
    {
        private readonly ICertificateDownloadLogRepository _repository;

        public CertificateDownloadLogController(ICertificateDownloadLogRepository repository)
        {
            _repository = repository;
        }

        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<CertificateDownloadLogDto>>> GetAll()
        {
            var logs = await _repository.GetAllAsync();
            var dtos = logs.Select(x => new CertificateDownloadLogDto
            {
                Id = x.Id,
                UserId = x.UserId,
                CertificateId = x.CertificateId,
                DownloadDate = x.DownloadDate,
                IpAddress = x.IpAddress
            });
            return Ok(dtos);
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<CertificateDownloadLogDto>> GetById([FromRoute] int id)
        {
            var log = await _repository.GetByIdAsync(id);
            if (log == null) return NotFound();
            
            var dto = new CertificateDownloadLogDto
            {
                Id = log.Id,
                UserId = log.UserId,
                CertificateId = log.CertificateId,
                DownloadDate = log.DownloadDate,
                IpAddress = log.IpAddress
            };
            return Ok(dto);
        }

        [HttpGet("user/{userId:Guid}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<CertificateDownloadLogDto>>> GetByUserId([FromRoute] Guid userId)
        {
            var logs = await _repository.GetByUserIdAsync(userId);
            var dtos = logs.Select(x => new CertificateDownloadLogDto
            {
                Id = x.Id,
                UserId = x.UserId,
                CertificateId = x.CertificateId,
                DownloadDate = x.DownloadDate,
                IpAddress = x.IpAddress
            });
            return Ok(dtos);
        }

        [HttpGet("certificate/{certificateId:int}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<CertificateDownloadLogDto>>> GetByCertificateId([FromRoute] int certificateId)
        {
            var logs = await _repository.GetByCertificateIdAsync(certificateId);
            var dtos = logs.Select(x => new CertificateDownloadLogDto
            {
                Id = x.Id,
                UserId = x.UserId,
                CertificateId = x.CertificateId,
                DownloadDate = x.DownloadDate,
                IpAddress = x.IpAddress
            });
            return Ok(dtos);
        }

        [HttpPost]
        [ProducesResponseType(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Add([FromBody] CertificateDownloadLogDto dto)
        {
            var entity = new CertificateDownloadLog
            {
                UserId = dto.UserId,
                CertificateId = dto.CertificateId,
                DownloadDate = dto.DownloadDate,
                IpAddress = dto.IpAddress
            };
            
            var created = await _repository.AddAsync(entity);
            
            var resultDto = new CertificateDownloadLogDto
            {
                Id = created.Id,
                UserId = created.UserId,
                CertificateId = created.CertificateId,
                DownloadDate = created.DownloadDate,
                IpAddress = created.IpAddress
            };
            
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, resultDto);
        }

        [HttpDelete("{id:int}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete([FromRoute] int id)
        {
            var deleted = await _repository.DeleteAsync(id);
            return deleted ? NoContent() : NotFound();
        }
    }
}
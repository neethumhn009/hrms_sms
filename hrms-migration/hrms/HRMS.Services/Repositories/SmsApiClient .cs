using System.Text.Json;
using HRMS.Entity.DTO.notificationDTO;
using HRMS.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace HRMS.Services.Repositories
{
    public class SmsApiClient : ISmsApiClient
    {
        private readonly HttpClient _httpClient;
        public SmsApiClient(HttpClient httpClient) => _httpClient = httpClient;

        public async Task<List<NotificationControlDto>> GetNotificationControlBySchoolAsync(int schoolId)
        {
            // Requires BaseAddress to be set in DI
            var resp = await _httpClient.GetAsync($"api/Notifications/notification-control-by-school/{schoolId}");
            if (!resp.IsSuccessStatusCode) return new List<NotificationControlDto>();

            var json = await resp.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<List<NotificationControlDto>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<NotificationControlDto>();
        }
    }
}

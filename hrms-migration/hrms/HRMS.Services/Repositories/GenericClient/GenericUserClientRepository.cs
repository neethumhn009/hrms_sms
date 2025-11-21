using HRMS.Services.Common.Behaviors;
using HRMS.Services.Interfaces.GenericClient;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;


namespace VisionPlus.Services.Services.GenericHttpClients
{
    public class GenericUserClientRepository : IGenericUserClientRepository
    {
        private readonly HttpClient _client;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GenericUserClientRepository> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public GenericUserClientRepository(HttpClient client,
            IConfiguration configuration, ILogger<GenericUserClientRepository> logger, IHttpContextAccessor httpContextAccessor)
        {
            _client = client;
            _configuration = configuration;
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
            client.BaseAddress = new Uri(configuration.GetValue<string>("ApiConfiguration:ClientUrl"));
        }
        public async Task<TResponse> PostAsAsync<TResponse>(string address, dynamic dynamicRequest)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"{address}");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            request.Content = new StringContent(JsonConvert.SerializeObject(dynamicRequest));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<TResponse>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }
            }
        }

        public async Task<TResponse> PostAsAsync<TResponse>(string address)
        {
            //string userName = _configuration["ApiConfiguration:ClientId"];
            //string password = _configuration["ApiConfiguration:ClientKey"];

            var request = new HttpRequestMessage(HttpMethod.Post, address);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            //var encodedData = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
            //client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", encodedData);

            var userToken = await GetUserToken();
            if (userToken == null)
            {
                throw new InvalidOperationException("Authorization failed.");
            }
            // string token = await GetToken();
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<TResponse>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }
            }

            //return JsonConvert.DeserializeObject<T>("");
        }
        public async Task<TResponse> DeleteAsync<TResponse>(string address)
        {
            string userName = _configuration["ApiConfiguration:ClientId"];
            string password = _configuration["ApiConfiguration:ClientKey"];
            var request = new HttpRequestMessage(HttpMethod.Delete, $"{address}");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            var encodedData = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<TResponse>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }

            }

        }
        public async Task<T> GetAsync<T>(string address)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            // var userToken = await GetUserToken();
            // if (userToken == null)
            // {
            //     throw new InvalidOperationException("Authorization failed.");
            // }

            // _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);

            try
            {
                using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        var result = await response.Content.ReadAsStringAsync();
                        return JsonConvert.DeserializeObject<T>(result);
                    }
                    else
                    {
                        var errorResult = await response.Content.ReadAsStringAsync();
                        _logger.LogWarning("Non-success status code: {StatusCode}, Response: {Response}", response.StatusCode, errorResult);
                        throw new Exception(errorResult);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while sending request to {Address}", address);
                throw;
            }
        }
      


        public async Task<T> GetAsync<T>(string address, dynamic dynamicRequest)
        {
            //string userName = _configuration["ApiConfiguration:ClientId"];
            //string password = _configuration["ApiConfiguration:ClientKey"];

            var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            request.Content = new StringContent(JsonConvert.SerializeObject(dynamicRequest));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);

            //var encodedData = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{userName}:{password}"));
            //client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", encodedData);

            //var userToken = await GetUserToken();
            //if (userToken == null)
            //{
            //    throw new InvalidOperationException("Authorization failed.");
            //}
            //// string token = await GetToken();
            //_client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", userToken);

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<T>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }
            }


        }
        public async Task<T> GetWithId<T>(string address)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, address);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<T>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }
            }


        }
        public async Task<TResponse> UpdateAsync<TResponse>(string address, dynamic dynamicRequest)
        {
            var request = new HttpRequestMessage(HttpMethod.Put, $"{address}");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
            string jsonString = JsonConvert.SerializeObject(dynamicRequest);
            _logger.LogInformation(jsonString);
            request.Content = new StringContent(JsonConvert.SerializeObject(dynamicRequest));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadAsStringAsync();
                    return JsonConvert.DeserializeObject<TResponse>(result);
                }
                else
                {
                    var errorResult = await response.Content.ReadAsStringAsync();
                    JsonConvert.DeserializeObject<Errors>(errorResult);
                    throw new Exception(errorResult);
                }
            }

        }

        public async Task<string> GetToken()
        {
            string userName = _configuration["ApiConfiguration:ClientId"] ?? "admin";
            string password = _configuration["ApiConfiguration:ClientKey"] ?? "123456";

            Dictionary<string, string> dicRequest = new Dictionary<string, string>();
            dicRequest.Add("UserName", userName);
            dicRequest.Add("Password", password);


            var request = new HttpRequestMessage(HttpMethod.Post, "api/Token/GenerateToken");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            request.Content = new StringContent(JsonConvert.SerializeObject(dicRequest));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(MediaTypeNames.Application.Json);

            using (var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead))
            {
                var result = await response.Content.ReadAsStringAsync();
                var token = JsonConvert.DeserializeObject<string>(result);
                return token;
            }
        }
        private Task<string> GetUserToken()
        {
            var token = _httpContextAccessor.HttpContext?.Request.Headers["Authorization"].ToString().Split(" ")[1];
            if (string.IsNullOrEmpty(token))
            {
                throw new InvalidOperationException("Authorization failed");
            }

            return Task.FromResult(token);
        }


    }
}

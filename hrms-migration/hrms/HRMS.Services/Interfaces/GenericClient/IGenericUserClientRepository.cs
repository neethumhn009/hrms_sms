using System;

namespace HRMS.Services.Interfaces.GenericClient
{
    public interface IGenericUserClientRepository
    {
        public Task<T> GetAsync<T>(string address);
        public Task<T> GetAsync<T>(string address, dynamic dynamicRequest);
        public Task<T> GetWithId<T>(string address);
        public Task<TResponse> PostAsAsync<TResponse>(string address, dynamic dynamicRequest);
        public Task<TResponse> PostAsAsync<TResponse>(string address);
        public Task<TResponse> UpdateAsync<TResponse>(string address, dynamic dynamicRequest);
        public Task<TResponse> DeleteAsync<TResponse>(string address);
    }
}
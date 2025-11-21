namespace HRMS.Services.Interfaces.GenericClient
{
    public interface IUserRepository
    {
        public Task<string> GetUserByIdAsync(string userId);

    }
}
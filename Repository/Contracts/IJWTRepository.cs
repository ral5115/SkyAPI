namespace SkyApi.Repository.Contracts
{
    public interface IJWTRepository
    {
        bool VerifyUser(string username, string password);
    }
}

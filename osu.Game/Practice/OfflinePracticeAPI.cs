using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Practice
{
    internal partial class OfflinePracticeAPI : DummyAPIAccess, IAPIProvider
    {
        public OfflinePracticeAPI()
        {
            Logout();
            Endpoints.SpectatorUrl = Endpoints.APIUrl;
            Endpoints.MultiplayerUrl = Endpoints.APIUrl;
            Endpoints.MetadataUrl = Endpoints.APIUrl;
        }

        void IAPIProvider.Login(string username, string password)
        {
        }

        void IAPIProvider.AuthenticateSecondFactor(string code)
        {
        }

        SessionVerificationMethod? IAPIProvider.SessionVerificationMethod => null;

        RegistrationRequest.RegistrationRequestErrors IAPIProvider.CreateAccount(string email, string username, string password) =>
            new RegistrationRequest.RegistrationRequestErrors { Message = "mania.practice uses a local profile." };
    }
}

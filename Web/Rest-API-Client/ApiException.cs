using System.Net;

namespace Web.Rest_API_Client
{
    public class ApiException(HttpStatusCode status, string body)
        : Exception($"API returned {(int)status} {status}: {body}")
    {
        public HttpStatusCode Status { get; } = status;
    }
}

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace SkyApi.Service
{
    public sealed class SameHostCorsPolicyProvider : ICorsPolicyProvider
    {
        public const string PolicyName = "SameHost";
        private readonly DefaultCorsPolicyProvider _defaultProvider;

        public SameHostCorsPolicyProvider(IOptions<CorsOptions> options)
        {
            _defaultProvider = new DefaultCorsPolicyProvider(options);
        }

        public Task<CorsPolicy?> GetPolicyAsync(HttpContext context, string? policyName)
        {
            if (policyName != PolicyName)
            {
                return _defaultProvider.GetPolicyAsync(context, policyName);
            }

            bool validHost = Uri.TryCreate($"http://{context.Request.Host.Value}", UriKind.Absolute, out var requestUri);
            var policy = new CorsPolicyBuilder()
                .SetIsOriginAllowed(origin =>
                    validHost &&
                    Uri.TryCreate(origin, UriKind.Absolute, out var originUri) &&
                    (originUri.Scheme == Uri.UriSchemeHttp || originUri.Scheme == Uri.UriSchemeHttps) &&
                    string.IsNullOrEmpty(originUri.UserInfo) &&
                    originUri.AbsolutePath == "/" &&
                    string.IsNullOrEmpty(originUri.Query) &&
                    string.IsNullOrEmpty(originUri.Fragment) &&
                    string.Equals(originUri.IdnHost, requestUri!.IdnHost, StringComparison.OrdinalIgnoreCase))
                .AllowAnyHeader()
                .AllowAnyMethod()
                .Build();

            return Task.FromResult<CorsPolicy?>(policy);
        }
    }
}

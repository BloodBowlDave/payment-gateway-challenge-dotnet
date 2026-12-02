using Xunit.Abstractions;
using Xunit.Sdk;

namespace PaymentGateway.Api.Tests;

/// <summary>
/// Marks tests that call the real bank simulator, so they need <c>docker-compose up</c> first.
/// Adds the trait <c>Category=Integration</c>, so they can be filtered:
/// <c>dotnet test --filter Category!=Integration</c> runs everything else.
/// </summary>
[TraitDiscoverer("PaymentGateway.Api.Tests.IntegrationTestDiscoverer", "PaymentGateway.Api.Tests")]
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class IntegrationTestAttribute : Attribute, ITraitAttribute;

public sealed class IntegrationTestDiscoverer : ITraitDiscoverer
{
    public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute)
    {
        yield return new KeyValuePair<string, string>("Category", "Integration");
    }
}

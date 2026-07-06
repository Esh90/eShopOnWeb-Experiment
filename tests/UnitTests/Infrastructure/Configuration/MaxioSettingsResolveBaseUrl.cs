using System;
using Microsoft.eShopWeb.Infrastructure.Configuration;
using Xunit;

namespace Microsoft.eShopWeb.UnitTests.Infrastructure.Configuration;

/// <summary>
/// Verifies the configurable-target-server requirement (§2.3): an explicit <c>Maxio:BaseUrl</c>
/// always wins; otherwise the host is derived from the subdomain per the OpenAPI server template.
/// </summary>
public class MaxioSettingsResolveBaseUrl
{
    [Fact]
    public void ExplicitBaseUrlWinsOverSubdomain()
    {
        var settings = new MaxioSettings { Subdomain = "apimatic-hackathon", BaseUrl = "http://localhost:8080" };

        Assert.Equal("http://localhost:8080", settings.ResolveBaseUrl());
    }

    [Fact]
    public void DerivesHostFromSubdomainWhenBaseUrlEmpty()
    {
        var settings = new MaxioSettings { Subdomain = "apimatic-hackathon", BaseUrl = "" };

        Assert.Equal("https://apimatic-hackathon.chargify.com", settings.ResolveBaseUrl());
    }

    [Fact]
    public void DerivesHostFromSubdomainWhenBaseUrlNull()
    {
        var settings = new MaxioSettings { Subdomain = "apimatic-hackathon", BaseUrl = null };

        Assert.Equal("https://apimatic-hackathon.chargify.com", settings.ResolveBaseUrl());
    }

    [Fact]
    public void ThrowsWhenNeitherBaseUrlNorSubdomainConfigured()
    {
        var settings = new MaxioSettings { Subdomain = "", BaseUrl = "" };

        Assert.Throws<InvalidOperationException>(() => settings.ResolveBaseUrl());
    }
}

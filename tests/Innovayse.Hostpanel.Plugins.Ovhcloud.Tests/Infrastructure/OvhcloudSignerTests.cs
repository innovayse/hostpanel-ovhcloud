using Innovayse.Hostpanel.Plugins.Ovhcloud.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Ovhcloud.Tests.Infrastructure;

/// <summary>
/// The request signature, against values computed outside the plugin from the documented formula
/// <c>"$1$" + SHA1_HEX(AS+"+"+CK+"+"+METHOD+"+"+QUERY+"+"+BODY+"+"+TSTAMP)</c>.
/// </summary>
public sealed class OvhcloudSignerTests
{
    /// <summary>
    /// A POST with a body signs the method, the full address, the body and the time stamp.
    /// </summary>
    [Fact]
    public void Sign_PostWithBody_MatchesTheDocumentedFormula()
    {
        var signature = OvhcloudSigner.Sign(
            "sample-app-secret",
            "sample-consumer-key",
            HttpMethod.Post,
            "https://eu.api.ovh.com/1.0/cloud/project/0123456789abcdef0123456789abcdef/instance",
            "{\"name\":\"web-0142\"}",
            1767225600);

        Assert.Equal("$1$e993516d9fcc7106906c6799eb821307dad19f39", signature);
    }

    /// <summary>
    /// A GET signs an empty body and the query string as part of the address.
    /// </summary>
    [Fact]
    public void Sign_GetWithQuery_SignsAnEmptyBody()
    {
        var signature = OvhcloudSigner.Sign(
            "sample-app-secret",
            "sample-consumer-key",
            HttpMethod.Get,
            "https://eu.api.ovh.com/1.0/cloud/project/0123456789abcdef0123456789abcdef/flavor?region=GRA11",
            string.Empty,
            1767225600);

        Assert.Equal("$1$f45b4236cfe40ca5ab12e770ca1ea5a072c57f80", signature);
    }
}

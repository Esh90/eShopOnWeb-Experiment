using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.eShopWeb.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

// UC0 operator tooling (§3, §4.1): idempotently verifies — and creates when missing — the product
// family, the two recurring plans, and the metered component that the integration expects, using
// the configured handles. NOT wired into the storefront or PublicApi; run by a developer/operator.
//
// Configuration (Maxio:*) is read from the shared user-secrets store and environment variables —
// the same secrets the hosts use. Never pass the API key on the command line or commit it.

var configuration = new ConfigurationBuilder()
    .AddUserSecrets(typeof(Program).Assembly, optional: true)
    .AddEnvironmentVariables()
    .Build();

var settings = configuration.GetSection("Maxio").Get<MaxioSettings>() ?? new MaxioSettings();

if (string.IsNullOrWhiteSpace(settings.ApiKey))
{
    Console.Error.WriteLine("Maxio:ApiKey is not configured. Set it via user-secrets or the Maxio__ApiKey environment variable.");
    return 1;
}

var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
};

using var http = new HttpClient { BaseAddress = new Uri(settings.ResolveBaseUrl().TrimEnd('/') + "/") };
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
    "Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{settings.ApiKey}:x")));
http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

Console.WriteLine($"Seeding Maxio site '{settings.Subdomain}' at {http.BaseAddress}");

// --- 1. Product family -------------------------------------------------------------------
var familyHandle = Fallback(settings.ProductFamilyHandle, "eshop-subscribe");
var families = await http.GetFromJsonAsync<List<FamilyWrapper>>("product_families.json", jsonOptions) ?? new();
var family = families.Find(f => f.ProductFamily?.Handle == familyHandle)?.ProductFamily;

if (family is null)
{
    Console.WriteLine($"Creating product family '{familyHandle}'...");
    var created = await PostAsync<FamilyWrapper>("product_families.json",
        new { product_family = new { name = "eShopSubscribe", handle = familyHandle } });
    family = created?.ProductFamily ?? throw new InvalidOperationException("Family creation returned no payload.");
}
Console.WriteLine($"  Product family: {family.Handle} (id {family.Id})");

// --- 2. Recurring plans ------------------------------------------------------------------
var products = await http.GetFromJsonAsync<List<ProductWrapper>>($"product_families/{family.Id}/products.json", jsonOptions) ?? new();

var pro = await EnsureProductAsync(products, Fallback(settings.DefaultProductHandle, "eshop-pro"), "Pro Plan", 29900);
var basic = await EnsureProductAsync(products, Fallback(settings.AlternateProductHandle, "basic-plan"), "Basic Plan", 2900);

// --- 3. Metered component ----------------------------------------------------------------
var componentHandle = Fallback(settings.MeteredComponentHandle, "api-call");
var components = await http.GetFromJsonAsync<List<ComponentWrapper>>($"product_families/{family.Id}/components.json", jsonOptions) ?? new();
var component = components.Find(c => c.Component?.Handle == componentHandle)?.Component;

if (component is null)
{
    Console.WriteLine($"Creating metered component '{componentHandle}'...");
    var created = await PostAsync<ComponentWrapper>($"product_families/{family.Id}/metered_components.json",
        new
        {
            metered_component = new
            {
                name = "API Calls",
                unit_name = "api call",
                handle = componentHandle,
                pricing_scheme = "per_unit",
                unit_price = "0.01"
            }
        });
    component = created?.Component ?? throw new InvalidOperationException("Component creation returned no payload.");
}
else if (component.Kind != "metered_component")
{
    Console.Error.WriteLine($"  WARNING: component '{componentHandle}' is of kind '{component.Kind}', not metered. " +
                            "It cannot be converted in place — archive it and recreate as Metered (UC0 failure scenario).");
}
Console.WriteLine($"  Metered component: {component.Handle} (id {component.Id}, kind {component.Kind}, unit_price {component.UnitPrice})");

// --- Summary -----------------------------------------------------------------------------
Console.WriteLine();
Console.WriteLine("Seed verified. Configuration values:");
Console.WriteLine($"  Maxio:ProductFamilyId     = {family.Id}");
Console.WriteLine($"  Maxio:DefaultProductId    = {pro.Id}   ({pro.Handle}, {pro.PriceInCents / 100m:C})");
Console.WriteLine($"  Maxio:AlternateProductId  = {basic.Id}   ({basic.Handle}, {basic.PriceInCents / 100m:C})");
Console.WriteLine($"  Maxio:MeteredComponentId  = {component.Id}   ({component.Handle})");
return 0;

async Task<ProductDto> EnsureProductAsync(List<ProductWrapper> existing, string handle, string name, long priceInCents)
{
    var product = existing.Find(p => p.Product?.Handle == handle)?.Product;
    if (product is null)
    {
        Console.WriteLine($"Creating product '{handle}'...");
        var created = await PostAsync<ProductWrapper>($"product_families/{family!.Id}/products.json",
            new
            {
                product = new
                {
                    name,
                    handle,
                    description = name,
                    price_in_cents = priceInCents,
                    interval = 1,
                    interval_unit = "month",
                    require_credit_card = false
                }
            });
        product = created?.Product ?? throw new InvalidOperationException($"Product '{handle}' creation returned no payload.");
    }
    Console.WriteLine($"  Product: {product.Handle} (id {product.Id}, {product.PriceInCents / 100m:C}/{product.IntervalUnit})");
    return product;
}

async Task<T?> PostAsync<T>(string path, object body)
{
    using var response = await http.PostAsJsonAsync(path, body, jsonOptions);
    if (!response.IsSuccessStatusCode)
    {
        var errorBody = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException($"POST {path} failed ({(int)response.StatusCode}): {errorBody}");
    }
    return await response.Content.ReadFromJsonAsync<T>(jsonOptions);
}

static string Fallback(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

// Wire DTOs (snake_case bound).
sealed class FamilyWrapper { public FamilyDto? ProductFamily { get; set; } }
sealed class FamilyDto { public int Id { get; set; } public string? Handle { get; set; } }
sealed class ProductWrapper { public ProductDto? Product { get; set; } }
sealed class ProductDto { public int Id { get; set; } public string? Handle { get; set; } public long PriceInCents { get; set; } public string? IntervalUnit { get; set; } }
sealed class ComponentWrapper { public ComponentDto? Component { get; set; } }
sealed class ComponentDto { public int Id { get; set; } public string? Handle { get; set; } public string? Kind { get; set; } public string? UnitPrice { get; set; } }

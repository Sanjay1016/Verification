using System.Text.Json;
using QuiptMapping.Adapters;
using QuiptMapping.Inference;
using QuiptMapping.Ml;
using QuiptMapping.Validation;
using QuiptMapping.XsltGen;
using QuiptMapping.ChannelInventoryDemo;

// Small demo app: two fake shops share one stock list in memory. Buying uses the same match-up code as the real API, then finds the hub SKU.
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// Find the project folder so config/ml.json loads, then wire up ML and matching like the main API does.
var contentRoot = InventoryDemoHosting.ResolveContentRoot(builder.Environment);
var mlConfig = InventoryDemoHosting.LoadMlConfig(builder.Environment);
builder.Services.AddSingleton(mlConfig);
builder.Services.AddQuiptMappingMl(mlConfig, contentRoot);
builder.Services.AddInferenceServices();

builder.Services.AddScoped<QuiptSpecAdapter>();
builder.Services.AddScoped<ChannelSpecAdapter>();
builder.Services.AddScoped<IXsltGenerator, XsltGenerator>();
builder.Services.AddScoped<IXsltValidator, XsltValidator>();
builder.Services.AddScoped<InventoryMappingPipeline>();
builder.Services.AddScoped<InferenceBackedSkuResolver>();

builder.Services.AddSingleton<SharedInventoryStore>();
builder.Services.AddSingleton<CanonicalSpecMapper>();

var app = builder.Build();

// Home page and two shop pages (HTML). Each shop page loads stock and buys using the listing JSON.
app.MapGet("/", () => Results.Content(LandingHtml(), "text/html; charset=utf-8"));

app.MapGet("/marketplace/alpha", () => Results.Content(StorefrontHtml("alpha", "Aurora Market", "#0d47a1", "#e3f2fd"), "text/html; charset=utf-8"));
app.MapGet("/marketplace/beta", () => Results.Content(StorefrontHtml("beta", "Nimbus Bazaar", "#1b5e20", "#e8f5e9"), "text/html; charset=utf-8"));

// Return all products, counts, and how each product looks in alpha vs beta (different JSON field names).
app.MapGet("/api/inventory", (SharedInventoryStore store, CanonicalSpecMapper mapper) =>
{
    var items = store.GetSnapshot().Select(i => new
    {
        i.Sku,
        i.Title,
        i.Specs,
        i.Quantity,
        channelListing = new
        {
            alpha = mapper.GetListingForDisplay("alpha", i.Sku),
            beta = mapper.GetListingForDisplay("beta", i.Sku)
        }
    }).ToList();
    return Results.Json(new { items });
});

// Buy by SKU string only: check alpha/beta, then take that many from shared stock if enough left.
app.MapPost("/api/marketplace/{platform}/purchase", (string platform, PurchaseRequest body, SharedInventoryStore store) =>
{
    if (body is null || string.IsNullOrWhiteSpace(body.Sku))
        return Results.BadRequest(new { error = "sku required" });
    var p = platform.Trim().ToLowerInvariant();
    if (p is not ("alpha" or "beta"))
        return Results.BadRequest(new { error = "platform must be alpha or beta" });
    var qty = body.Quantity < 1 ? 1 : body.Quantity;
    var (ok, remaining, message) = store.TryPurchase(p, body.Sku.Trim(), qty);
    if (!ok)
        return Results.Json(new { ok = false, message, remaining }, statusCode: StatusCodes.Status409Conflict);
    return Results.Json(new
    {
        ok = true,
        platform = p,
        sku = body.Sku,
        quantitySold = qty,
        remaining,
        message = "Inventory updated for all connected channels (shared hub)."
    });
});

// Buy using the shop's listing JSON: match fields to the hub, pick the hub SKU, then lower stock for everyone.
app.MapPost("/api/marketplace/{platform}/purchase-by-spec", (string platform, PurchaseBySpecRequest body, SharedInventoryStore store, InferenceBackedSkuResolver skuResolver) =>
{
    if (body is null)
        return Results.BadRequest(new { error = "body required" });
    var p = platform.Trim().ToLowerInvariant();
    if (p is not ("alpha" or "beta"))
        return Results.BadRequest(new { error = "platform must be alpha or beta" });
    if (body.Listing.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        return Results.BadRequest(new { error = "listing is required (JSON object with channel-specific attributes)" });
    if (body.Listing.ValueKind != JsonValueKind.Object)
        return Results.BadRequest(new { error = "listing must be a JSON object (channel-specific attributes)" });

    var qty = body.Quantity < 1 ? 1 : body.Quantity;
    if (!skuResolver.TryResolveSku(p, body.Listing, out var sku, out var mapDetail))
        return Results.Json(new { ok = false, message = mapDetail }, statusCode: StatusCodes.Status400BadRequest);

    var (ok, remaining, message) = store.TryPurchase(p, sku, qty);
    if (!ok)
        return Results.Json(new { ok = false, resolvedSku = sku, message, remaining, mappingNote = mapDetail }, statusCode: StatusCodes.Status409Conflict);

    return Results.Json(new
    {
        ok = true,
        platform = p,
        resolvedSku = sku,
        quantitySold = qty,
        remaining,
        mappingNote = mapDetail,
        pipeline = "QuiptMapping.Inference IMappingEngine (same stack as POST /api/Mapping/generate)",
        message = "Listing attributes aligned via inference; hub SKU decremented for all channels."
    });
});

// Put stock back to the starting numbers (demo reset button).
app.MapPost("/api/inventory/reset", (SharedInventoryStore store) =>
{
    store.Reset();
    return Results.Json(new { ok = true, inventory = new { items = store.GetSnapshot() } });
});

Console.WriteLine();
Console.WriteLine("  Dummy dual-marketplace + shared inventory demo");
Console.WriteLine("  Open http://localhost:5100/ (or the URL printed above)");
Console.WriteLine("  Marketplace A: /marketplace/alpha   |   B: /marketplace/beta");
Console.WriteLine("  Shared stock: purchase on either site updates the same quantities.");
Console.WriteLine("  Purchases: matcher + XSLT path like the API → hub SKU → shared stock count.");
Console.WriteLine();

app.Run();

// Short intro page with links to both shops.
static string LandingHtml() => """
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"/><title>Channel inventory demo</title>
<style>body{font-family:system-ui,sans-serif;max-width:640px;margin:2rem auto;line-height:1.5}a{display:inline-block;margin:.5rem .75rem 0 0}</style></head><body>
<h1>Shared inventory hub (demo)</h1>
<p>Two fake shops share one stock list in memory. Each shop sends <strong>different JSON field names</strong>. The hub uses the <strong>same matcher as the real API</strong> (<code>IMappingEngine</code>, with synonyms / ML from <code>config/ml.json</code>), lines the values up with shared hub fields, then lowers the count on that SKU for everyone.</p>
<ul>
<li><a href="/marketplace/alpha">Aurora Market (alpha)</a></li>
<li><a href="/marketplace/beta">Nimbus Bazaar (beta)</a></li>
</ul>
<p><small>API: <code>GET /api/inventory</code> (includes <code>channelListing</code> per row) · <code>POST /api/marketplace/{alpha|beta}/purchase-by-spec</code> JSON <code>{"listing":{...},"quantity":1}</code> · direct SKU: <code>.../purchase</code> · <code>POST /api/inventory/reset</code></small></p>
</body></html>
""";

// One HTML template with blanks filled in for each shop (colors, title, which site id the JavaScript uses).
static string StorefrontHtml(string platformId, string title, string accent, string bg)
{
    // Raw string so braces in CSS/JS are not treated as C# string holes.
    const string tpl = """
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"/><title>__TITLE__</title>
<style>
body{font-family:system-ui,sans-serif;background:__BG__;margin:0;padding:1.5rem;}
h1{color:__ACCENT__;} table{border-collapse:collapse;width:100%;max-width:960px;background:#fff;border-radius:8px;overflow:hidden;box-shadow:0 2px 8px rgba(0,0,0,.08);}
th,td{padding:.75rem 1rem;text-align:left;border-bottom:1px solid #eee;}
th{background:__ACCENT__;color:#fff;}
button{cursor:pointer;padding:.4rem .9rem;border-radius:6px;border:0;background:__ACCENT__;color:#fff;font-weight:600;}
button:disabled{opacity:.5;cursor:not-allowed;}
#msg{margin:1rem 0;padding:.75rem;border-radius:6px;display:none;}
.msg-ok{background:#c8e6c9;color:#1b5e20;} .msg-err{background:#ffcdd2;color:#b71c1c;}
a{color:__ACCENT__;}
</style></head><body>
<h1>__TITLE__</h1>
<p><a href="/">← Hub</a> · <a href="/marketplace/alpha">Aurora</a> · <a href="/marketplace/beta">Nimbus</a></p>
<p style="max-width:900px;font-size:14px;color:#333;">Each row shows <strong>this shop’s</strong> listing JSON. <strong>Buy</strong> runs the matcher plus a small lookup table on the hub fields (more detail in <code>docs/INVENTORY_AND_MAPPING_TECHNICAL.md</code>).</p>
<div id="msg"></div>
<table><thead><tr><th>Hub SKU</th><th>Product</th><th>Hub specs (text)</th><th>This shop’s listing JSON</th><th>Stock</th><th></th></tr></thead><tbody id="rows"></tbody></table>
<script>
const PLATFORM = "__PLATFORM__";
function escapeHtml(s) {
  return String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');
}
async function load() {
  const r = await fetch('/api/inventory');
  const data = await r.json();
  const tb = document.getElementById('rows');
  tb.innerHTML = '';
  for (const it of data.items) {
    const listing = PLATFORM === 'alpha' ? it.channelListing.alpha : it.channelListing.beta;
    const tr = document.createElement('tr');
    const qCell = document.createElement('td');
    qCell.textContent = String(it.quantity);
    const listCell = document.createElement('td');
    const pre = document.createElement('pre');
    pre.style.margin = '0';
    pre.style.fontSize = '11px';
    pre.style.maxWidth = '280px';
    pre.style.whiteSpace = 'pre-wrap';
    pre.textContent = JSON.stringify(listing, null, 2);
    listCell.appendChild(pre);
    const btnTd = document.createElement('td');
    const btn = document.createElement('button');
    btn.textContent = 'Buy 1 (via spec map)';
    btn.disabled = it.quantity < 1;
    btn.onclick = async function() {
      const res = await fetch('/api/marketplace/' + PLATFORM + '/purchase-by-spec', {
        method: 'POST', headers: {'Content-Type':'application/json'},
        body: JSON.stringify({ listing: listing, quantity: 1 })
      });
      const msg = document.getElementById('msg');
      msg.style.display = 'block';
      const j = await res.json().catch(function() { return {}; });
      if (res.ok) {
        msg.className = 'msg-ok';
        msg.textContent = (j.mappingNote || 'Mapped') + ' Resolved hub SKU: ' + (j.resolvedSku || '') + '. Other marketplace updates on refresh.';
        load();
      } else {
        msg.className = 'msg-err';
        msg.textContent = j.message || j.error || res.statusText;
      }
    };
    btnTd.appendChild(btn);
    const c0 = document.createElement('td');
    const c1 = document.createElement('td');
    const c2 = document.createElement('td');
    c0.innerHTML = '<code>' + escapeHtml(it.sku) + '</code>';
    c1.textContent = it.title;
    c2.textContent = it.specs;
    tr.appendChild(c0);
    tr.appendChild(c1);
    tr.appendChild(c2);
    tr.appendChild(listCell);
    tr.appendChild(qCell);
    tr.appendChild(btnTd);
    tb.appendChild(tr);
  }
}
load();
setInterval(load, 8000);
</script>
</body></html>
""";
    // Make title/colors/platform safe so they cannot break the HTML page.
    static string Q(string s) => System.Net.WebUtility.HtmlEncode(s);
    return tpl
        .Replace("__TITLE__", Q(title), StringComparison.Ordinal)
        .Replace("__ACCENT__", Q(accent), StringComparison.Ordinal)
        .Replace("__BG__", Q(bg), StringComparison.Ordinal)
        .Replace("__PLATFORM__", Q(platformId), StringComparison.Ordinal);
}

// In-memory stock table both shops read; a lock keeps updates from stepping on each other.
public sealed class SharedInventoryStore
{
    private readonly object _lock = new();
    private List<InventoryItem> _items;

    public SharedInventoryStore()
    {
        _items = Seed();
    }

    // Starting products and how many of each we pretend to have.
    private static List<InventoryItem> Seed() =>
    [
        new("IPHONE17PRO-256-TIT", "Apple iPhone 17 Pro", "256 GB · Titanium · Unlocked", 12),
        new("IPHONE17PRO-512-BLK", "Apple iPhone 17 Pro", "512 GB · Black Titanium · Unlocked", 5),
        new("ACCESS-USBC-2M", "USB-C Cable", "2 m · braided", 40),
    ];

    // Throw away current rows and load the starting list again.
    public void Reset()
    {
        lock (_lock)
            _items = Seed();
    }

    // Hand callers a copy so they cannot change our list behind our back.
    public IReadOnlyList<InventoryItemDto> GetSnapshot()
    {
        lock (_lock)
            return _items.Select(i => new InventoryItemDto(i.Sku, i.Title, i.Specs, i.Quantity)).ToList();
    }

    // Under the lock: find the line, check count, subtract if OK. Platform name is only for error text.
    public (bool Ok, int Remaining, string Message) TryPurchase(string platform, string sku, int quantity)
    {
        lock (_lock)
        {
            var item = _items.FirstOrDefault(i => string.Equals(i.Sku, sku, StringComparison.OrdinalIgnoreCase));
            if (item is null)
                return (false, 0, $"Unknown SKU: {sku}");
            if (item.Quantity < quantity)
                return (false, item.Quantity, $"Insufficient stock on {platform}. Only {item.Quantity} left.");
            item.Quantity -= quantity;
            return (true, item.Quantity, "");
        }
    }
}

// One product row in the hub: SKU and count can change; title/specs are just for show.
public sealed class InventoryItem
{
    public InventoryItem(string sku, string title, string specs, int quantity)
    {
        Sku = sku;
        Title = title;
        Specs = specs;
        Quantity = quantity;
    }

    public string Sku { get; }
    public string Title { get; }
    public string Specs { get; }
    public int Quantity { get; set; }
}

public record InventoryItemDto(string Sku, string Title, string Specs, int Quantity);

public record PurchaseRequest(string? Sku, int Quantity = 1);

/// <summary>Listing fields from the shop; we match them to the hub SKU before lowering stock.</summary>
public record PurchaseBySpecRequest(JsonElement Listing, int Quantity = 1);

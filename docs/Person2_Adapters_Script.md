# Person 2: Spec Adapters

**Role:** Parsing Quipt and channel specs from JSON/XML into CategoryModel.

---

## Presentation Script (~2–3 min)

> "I'm responsible for the **spec adapters** – turning Quipt and channel specs into our canonical **CategoryModel**.
>
> We have **QuiptSpecAdapter** and **ChannelSpecAdapter**, both implementing **ISpecAdapter**. They handle:
>
> - **JSON**: generic `{ id, name, attributes }` and Quipt-specific formats.
> - **XML**: Quipt catalog `Catalog/Attributes/Attribute` with Code/Value, and generic attribute lists.
>
> For unknown schemas, we infer structure from attribute arrays, which keeps the pipeline flexible.
>
> The adapters are **unchanged in Sprint 3** – they still output the same **CategoryModel** with **AttributeModel** (Key, DisplayName, DataType, Required, EnumValues). That same shape feeds:
>
> - the **inference / ML** layer (matching), and  
> - the **DatasetTool** (Sprint 3), which builds **training rows** from gold JSON + these specs.
>
> So one canonical model drives API, heuristics, ML features, and dataset generation."

---

## Code Explanation: ISpecAdapter

```csharp
public interface ISpecAdapter
{
    CategoryModel ParseJson(string json);
    CategoryModel ParseXml(string xml);
}
```

- Same contract for both Quipt and channel adapters.
- Output is always CategoryModel.

---

## Code Explanation: QuiptSpecAdapter ParseJson

```csharp
public CategoryModel ParseJson(string json)
{
    using var doc = JsonDocument.Parse(json);
    var root = doc.RootElement;

    if (root.TryGetProperty("categoryId", out _))
        return ParseQuiptTaxonomyJson(root);
    if (root.TryGetProperty("attributes", out _))
        return ParseGenericSpecJson(root);

    return InferFromJson(root);
}
```

- Tries known schemas first.
- Falls back to inference for unknown formats.

---

## Code Explanation: ParseGenericSpecJson (simplified)

```csharp
// Expects: { "id": "...", "name": "...", "attributes": [ { "key", "displayName", "dataType", "required", "enumValues" } ] }
var attrs = root.GetProperty("attributes")
    .EnumerateArray()
    .Select(a => new AttributeModel { Key = a.GetProperty("key").GetString()!, ... })
    .ToList();
return new CategoryModel { Id = ..., Name = ..., Attributes = attrs };
```

---

## Code Explanation: XML – Quipt Catalog

```csharp
var attributes = root.Descendants()
    .Where(e => e.Name.LocalName == "Attribute")
    .ToList();
// Each Attribute has Code + Value (or Value/a:string)
```

- `LocalName` ignores namespaces.
- Works with Quipt `xmlns`.

---

## Sprint 3 connection (dataset)

- **DatasetBuilder** (in `QuiptMapping.Ml`) uses the same **CategoryModel** graphs as production: gold files list `(targetKey → sourceKey)` pairs; for each pair it emits positive rows and sampled negative rows into **`artifacts/ml/dataset.csv`**.
- No change to adapter contracts—only additional **consumers** of `CategoryModel`.

---

## Key Files

- `src/QuiptMapping.Adapters/ISpecAdapter.cs`
- `src/QuiptMapping.Adapters/QuiptSpecAdapter.cs`
- `src/QuiptMapping.Adapters/ChannelSpecAdapter.cs`

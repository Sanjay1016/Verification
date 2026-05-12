# Person 4: XSLT Generator & Validation

**Role:** Generate XSLT 1.0 from mappings and validate it with sample XML.

---

## Presentation Script (~2–3 min)

> "I'm responsible for **XSLT generation and validation**.
>
> **XsltGenerator** builds **XSLT 1.0** that:
> - Wraps output in ChannelListings and ChannelListing.
> - Matches Quipt InventoryVirtualResult items.
> - Emits one element per **selected mapping**, with values from **SourceXPath** (or the default attribute pattern) into the Quipt catalog shape.
>
> Sprint 3 does **not** change the XSLT generator contract: it still consumes **MappingResult** from the engine. Whether scores came from pure heuristics or **hybrid/ONNX** only affects **which** mappings win and their **NeedsReview** flags—not the XSLT structure.
>
> We escape only &, <, >, and " for XML attributes – not single quotes, which would break XPath literals.
>
> **XsltValidator** uses **XslCompiledTransform** to compile the XSLT and run it on **sampleCatalogXml**, returning XsltCompiles, TransformSucceeded, and errors.
>
> **Inference** provides **XPathResolver** so each mapping can carry a resolved XPath; if resolution fails, we still emit a **fallback** XPath and flag **NeedsReview**—validation can still succeed on sample XML if the transform runs."

---

## Code Explanation: XsltGenerator Structure

```csharp
// Root template
<xsl:template match="/">
  <ChannelListings>
    <xsl:apply-templates select="//*[local-name()='InventoryVirtualResult']"/>
  </ChannelListings>
</xsl:template>

// Per-item template
<xsl:template match="*[local-name()='InventoryVirtualResult']">
  <ChannelListing>
    <!-- One element per mapping, xsl:value-of select= SourceXPath -->
  </ChannelListing>
</xsl:template>
```

- `local-name()` avoids namespace issues.
- One output element per mapping.
- Includes mappings where **NeedsReview** is true but **Score ≥ 0.5** (generator filter).

---

## Code Explanation: EscapeForXmlAttribute

```csharp
return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
// Do NOT replace ' - breaks XPath literals like 'InventoryVirtualResult'
```

- Fixes XSLT compile errors from over-escaping.

---

## Code Explanation: XsltValidator

```csharp
var transform = new XslCompiledTransform();
transform.Load(xsltReader);
xsltCompiles = true;

if (!string.IsNullOrWhiteSpace(sampleXml))
{
    transform.Transform(inputReader, null, outputWriter);
    transformSucceeded = true;
}

return new ValidationReport { XsltCompiles, TransformSucceeded, Errors };
```

- Compile and optional transform run.
- Errors collected for API response.

---

## Sprint 3 note

- **ONNX / hybrid** affects **mapping selection** upstream; **XsltGenerator** and **XsltValidator** are unchanged in API surface.
- A response can show **transformSucceeded: true** while **needsReview: true** (e.g. XPath not verified on sample)—validation proves the stylesheet runs, not that production XML is guaranteed.

---

## Key Files

- `src/QuiptMapping.XsltGen/XsltGenerator.cs`
- `src/QuiptMapping.XsltGen/XsltGeneratorOptions.cs`
- `src/QuiptMapping.Validation/XsltValidator.cs`

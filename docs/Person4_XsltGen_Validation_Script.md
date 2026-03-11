# Person 4: XSLT Generator & Validation

**Role:** Generate XSLT 1.0 from mappings and validate it with sample XML.

---

## Presentation Script (~2–3 min)

> "I'm responsible for **XSLT generation and validation**.
>
> **XsltGenerator** builds XSLT 1.0 that:
> - Wraps output in ChannelListings and ChannelListing.
> - Matches Quipt InventoryVirtualResult items.
> - Emits one element per mapping, with values from XPath into Catalog/Attributes/Attribute.
>
> We escape only &, <, >, and " for XML attributes – not single quotes, which would break XPath.
>
> **XsltValidator** uses XslCompiledTransform to compile the XSLT and run it on sample XML, returning XsltCompiles, TransformSucceeded, and errors.
>
> In Sprint 2, the Inference layer has **XPathResolver** to find the best XPath from sample XML – but XsltGenerator still uses the AttributeValueXPathPattern with SourceKey. Validation behavior is unchanged."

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
    <RAM_Size><xsl:value-of select=".//*[local-name()='Catalog']/.../Attribute[Code='RAMSIZE']/Value/..."/></RAM_Size>
    ...
  </ChannelListing>
</xsl:template>
```

- `local-name()` avoids namespace issues.
- One output element per mapping.
- Includes mappings where NeedsReview is true but Score ≥ 0.5.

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

## Code Explanation: AttributeValueXPathPattern

```csharp
".//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']"
```

- `{0}` is the source attribute key (e.g. RAMSIZE).
- Targets Quipt catalog structure with namespaces.
- XPathResolver (Inference) verifies patterns against sample XML.

---

## Key Files

- `src/QuiptMapping.XsltGen/XsltGenerator.cs`
- `src/QuiptMapping.XsltGen/XsltGeneratorOptions.cs`
- `src/QuiptMapping.Validation/XsltValidator.cs`

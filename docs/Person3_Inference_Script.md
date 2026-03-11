# Person 3: Inference Engine

**Role:** Semantic matching, compatibility checks, XPath resolution, and mapping.

---

## Presentation Script (~2–3 min)

> "I'm responsible for the **inference engine** – matching Quipt attributes to channel attributes with stronger semantic matching in Sprint 2.
>
> Sprint 2 components:
>
> 1. **NormalizationPipeline** – lowercasing, snake/camel/kebab splitting, number+unit normalization (e.g. 16 GB→16gb), abbreviation expansion, synonym canonicalization, basic plural stemming.
>
> 2. **SynonymDictionary** – loaded from `config/synonyms.json`, bidirectional synonyms and phrase synonyms (screen size↔display size).
>
> 3. **WeightedScorer** – token Jaccard, Levenshtein, displayName weighting, conflict penalties. Score in [0,1].
>
> 4. **CompatibilityChecker** – DataType multiplier, enum compatibility (boost overlap, flag NeedsReview when target has enum but source doesn’t), required-target gaps.
>
> 5. **XPathResolver** – tries multiple XPath patterns against sample XML to resolve the best one; marks NeedsReview if unresolved.
>
> 6. **MappingEngine** – wires it all; ComputeMappings now takes optional sampleCatalogXml for XPath resolution."

---

## Code Explanation: NormalizationPipeline

```csharp
// Pipeline: number collapse → tokenize (split snake/camel/kebab) → abbreviation expand → synonym canonical → stem plural
s = NumberUnitPattern.Replace(s, m => m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant());  // "16 GB" → "16gb"
var tokens = TokenizeWithSplitting(s);   // screen_size → ["screen","size"]
tokens = tokens.Select(t => _abbreviations.Expand(t)).ToList();
tokens = tokens.Select(t => _synonyms.GetCanonical(t)).ToList();
tokens = tokens.Select(StemPlural).ToList();
```

- Extensible; uses SynonymDictionary and AbbreviationDictionary from config.
- No heavy NLP – pure rules and heuristics.

---

## Code Explanation: WeightedScorer

```csharp
var scoreResult = _scorer.Compute(sourceKey, sourceDisplayName, targetKey, targetDisplayName);
// Returns: TokenOverlap, DisplayOverlap, LevenshteinSimilarity, ConflictPenalty, SynonymHit, FinalScore

// Weights: 0.35*keyToken + 0.50*displayToken + 0.15*levenshtein when display names exist
// Conflict penalty (e.g. color vs storage) applied
```

- FinalScore in [0,1], deterministic.
- Explains via ScoreResult for rationale and Diagnostics.

---

## Code Explanation: CompatibilityChecker

```csharp
var typeMult = _compatibility.GetDataTypeMultiplier(source.DataType, target.DataType);
var (enumMult, needsReview) = _compatibility.GetEnumCompatibility(source, target);
// enum: boost if both have enums with overlap; flag NeedsReview if target has enum, source doesn't
```

- Required target gaps still surfaced in UnmappedRequiredTarget.

---

## Code Explanation: XPathResolver

```csharp
var result = _xpathResolver.Resolve(sourceKey, sampleCatalogXml);
// Tries patterns: Catalog/Attributes/Attribute[Code='X']/Value/string, fallbacks
// Returns (XPath, Success, Warning)
// MappingEngine: NeedsReview = true if !Success
```

- Sample XML used only when provided.
- Fallback XPath used when no pattern matches.

---

## Code Explanation: MappingEngine FindBestMatch

```csharp
var scoreResult = _scorer.Compute(sourceAttr.Key, sourceAttr.DisplayName, targetAttr.Key, ...);
var typeMult = _compatibility.GetDataTypeMultiplier(...);
var enumResult = _compatibility.GetEnumCompatibility(sourceAttr, targetAttr);
var score = rawScore * typeMult * enumResult.Multiplier;

var rationale = $"token_overlap={...}; levenshtein={...}; type=compatible; synonym_hit=yes";
var xpathResult = _xpathResolver.Resolve(sourceAttr.Key, sampleCatalogXml);
var diagnostics = new Dictionary<string, object> { ["token_overlap"] = ..., ["levenshtein"] = ..., ... };

best = new MappingCandidate {
    Score = cappedScore,
    Rationale = rationale,
    Diagnostics = diagnostics,
    NeedsReview = cappedScore < threshold || enumResult.NeedsReview || !xpathResult.Success,
    ...
};
```

---

## Key Files

- `src/QuiptMapping.Inference/Normalization/NormalizationPipeline.cs`
- `src/QuiptMapping.Inference/Config/SynonymDictionary.cs`
- `src/QuiptMapping.Inference/Config/AbbreviationDictionary.cs`
- `src/QuiptMapping.Inference/Scoring/WeightedScorer.cs`
- `src/QuiptMapping.Inference/Compatibility/CompatibilityChecker.cs`
- `src/QuiptMapping.Inference/XPath/XPathResolver.cs`
- `src/QuiptMapping.Inference/MappingEngine.cs`
- `src/QuiptMapping.Inference/ServiceCollectionExtensions.cs`

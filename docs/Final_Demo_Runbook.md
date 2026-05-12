# Final Demo Runbook

This runbook keeps the final presentation aligned to the project requirements in `Project_Section_V1.0`:
- API accepts Quipt + channel specs
- inference maps attributes
- API generates XSLT 1.0
- validation compiles and executes transform

## 1) One-time prep

From repo root:

```powershell
dotnet restore QuiptMapping.sln
dotnet build QuiptMapping.sln -c Release
dotnet test QuiptMapping.sln -c Release --no-build
```

## 2) Start API

```powershell
dotnet run --project src/QuiptMapping.Api/QuiptMapping.Api.csproj -c Release --no-build
```

Expected:
- API starts on localhost
- Swagger is reachable at `/swagger`

## 3) Demo call (standard flow)

Use `samples/request.json` with `POST /api/Mapping/generate`.

Callouts during demo:
- `mappings.selected` has ranked source-target mappings
- each mapping shows explainability (`rationale`, `diagnostics`)
- `xslt` contains generated XSLT 1.0
- `validation.xsltCompiles` and `validation.transformSucceeded` are `true`

## 4) Demo call (template-first inference)

Send a request with `quiptSpec` and without `channelSpec`, using:
- `inferenceMode: "template-first"`
- optional `marketplaceHint: "amazon"` or `"ebay"`

Callouts:
- `inference.inferredChannelSpec` is `true`
- `inference.strategy` is `template-first`
- response still includes mappings, XSLT, and validation.

## 5) Benchmark evidence

Run:

```powershell
dotnet test QuiptMapping.sln -c Release --no-build --filter "FullyQualifiedName~MappingBenchmarkTests" --logger "console;verbosity=detailed"
```

Show:
- Top-1 accuracy
- required coverage
- mode (`heuristic_only`, `ml_only`, `hybrid`)

## 6) Common presentation Q&A

- Why hybrid?  
  To combine deterministic rules with ML and semantic similarity.

- What if channel spec is missing?  
  Template-first inference can infer a channel profile from local catalog profiles.

- How is output validated?  
  API validates generated XSLT by compile + transform execution on sample XML.

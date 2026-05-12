using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

namespace QuiptMapping.Ml;

// ONNX MiniLM sentence encoder + tokenizer: optional semantic similarity for hybrid scoring.

/// <summary>
/// Runs sentence-transformers MiniLM (ONNX export with <c>sentence_embedding</c> output) for cosine similarity between two texts.
/// </summary>
public sealed class MiniLmOnnxEngine : IDisposable
{
    public const int EmbeddingDimensions = 384;
    private const string OutputName = "sentence_embedding";

    private readonly BertTokenizer _tokenizer;
    private readonly int _maxLength;
    private readonly long _padId;
    private readonly InferenceSession? _session;

    private MiniLmOnnxEngine(
        BertTokenizer tokenizer,
        InferenceSession session,
        int maxLength,
        long padId)
    {
        _tokenizer = tokenizer;
        _session = session;
        _maxLength = maxLength;
        _padId = padId;
    }

    public bool IsAvailable => _session != null;

    /// <summary>
    /// Try to load MiniLM ONNX + vocab. Returns null if files are missing or load fails.
    /// </summary>
    public static MiniLmOnnxEngine? TryCreate(
        ILogger<MiniLmOnnxEngine> logger,
        string modelPath,
        string vocabPath,
        int maxLength)
    {
        if (!File.Exists(modelPath) || !File.Exists(vocabPath))
        {
            logger.LogInformation("MiniLM disabled: model or vocab not found (model={Model}, vocab={Vocab})", modelPath, vocabPath);
            return null;
        }

        try
        {
            // BertTokenizer from vocab + ORT session with standard input_ids/attention_mask feeds.
            var options = new BertOptions
            {
                LowerCaseBeforeTokenization = true,
                ApplyBasicTokenization = true,
            };
            var tokenizer = BertTokenizer.Create(vocabPath, options);
            var session = new InferenceSession(modelPath);
            var padId = (long)tokenizer.PaddingTokenId;
            logger.LogInformation("MiniLM ONNX loaded from {Model}", Path.GetFullPath(modelPath));
            return new MiniLmOnnxEngine(tokenizer, session, maxLength, padId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "MiniLM ONNX load failed (if Optimum wrote external weights, ensure model.onnx_data sits beside model.onnx).");
            return null;
        }
    }

    /// <summary>
    /// Cosine similarity between L2-normalized embeddings (same as dot product), in [-1, 1].
    /// </summary>
    public double CosineSimilarity(string left, string right)
    {
        // Embeddings are L2-normalized server-side so dot product equals cosine.
        if (_session == null) return 0;
        if (string.IsNullOrWhiteSpace(left)) left = " ";
        if (string.IsNullOrWhiteSpace(right)) right = " ";

        var a = EncodeNormalized(left);
        var b = EncodeNormalized(right);
        double dot = 0;
        for (var i = 0; i < EmbeddingDimensions; i++)
            dot += a[i] * b[i];
        return Math.Clamp(dot, -1.0, 1.0);
    }

    private float[] EncodeNormalized(string text)
    {
        // Tokenize+truncate to max length, build padded tensors, run model, normalize output vector.
        var ids = _tokenizer.EncodeToIds(
            text,
            _maxLength,
            addSpecialTokens: true,
            normalizedText: out _,
            charsConsumed: out _,
            considerPreTokenization: true,
            considerNormalization: true);

        var tokenCount = Math.Min(ids.Count, _maxLength);
        var inputIds = new DenseTensor<long>(new[] { 1, _maxLength });
        var attn = new DenseTensor<long>(new[] { 1, _maxLength });
        for (var i = 0; i < _maxLength; i++)
        {
            var id = i < tokenCount ? ids[i] : (int)_padId;
            inputIds[0, i] = id;
            attn[0, i] = id == _padId ? 0 : 1;
        }

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", inputIds),
            NamedOnnxValue.CreateFromTensor("attention_mask", attn),
        };

        using var results = _session!.Run(inputs);
        var outTensor = results.First(o => o.Name == OutputName).AsTensor<float>();
        if (outTensor == null || outTensor.Length < EmbeddingDimensions)
            throw new InvalidOperationException("Unexpected MiniLM output shape.");

        var vec = new float[EmbeddingDimensions];
        for (var i = 0; i < EmbeddingDimensions; i++)
            vec[i] = outTensor[0, i];
        return vec;
    }

    public void Dispose()
    {
        _session?.Dispose();
    }
}

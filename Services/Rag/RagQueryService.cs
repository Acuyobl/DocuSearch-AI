using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DocuSearch.Models;
using Microsoft.Extensions.Options;

namespace DocuSearch.Services.Rag;

public sealed record RagCitation(string DocumentCode, string Title, int PageNumber, int ChunkIndex,
    double Score, string Text);

/// <param name="Outcome">Resultado normalizado (<see cref="RagOutcome"/>) para observabilidad.</param>
public sealed record RagQueryResponse(string Answer, IReadOnlyList<RagCitation> Sources, string Engine, long LatencyMs,
    string Outcome = RagOutcome.Extractive);

/// <summary>Resultados posibles de una consulta RAG, tal como se guardan en la bitácora.</summary>
public static class RagOutcome
{
    /// <summary>Respuesta generada por el motor y aceptada por la verificación AG-02.</summary>
    public const string Generated = "generated";
    /// <summary>Respuesta extractiva porque no había motor generativo activo o no se pidió generar.</summary>
    public const string Extractive = "extractive";
    /// <summary>El motor falló y se devolvió la extractiva.</summary>
    public const string EngineFallback = "engine_fallback";
    /// <summary>La respuesta generada no superó AG-02 y se devolvió la extractiva.</summary>
    public const string VerificationFailed = "verification_failed";
    /// <summary>El índice por fragmentos no aportó fuentes autorizadas.</summary>
    public const string NoCoverage = "no_coverage";
    /// <summary>El usuario perdió permiso sobre alguna fuente durante la consulta.</summary>
    public const string AccessDenied = "access_denied";
}

/// <summary>Consulta RAG completa: retrieval híbrido, augmentación, generación y verificación.</summary>
public sealed class RagQueryService(
    DocumentService documents,
    IRagRetriever retriever,
    IRagEmbedder embedder,
    AssistantRuntime assistant,
    OpenCodeClient? opencode,
    ILogger<RagQueryService> logger,
    AgentObservability? observability = null,
    IOptions<RagOptions>? options = null,
    IAiGovernance? aiGovernance = null,
    LangGraphRagService? langGraph = null,
    DeepSeekClient? deepSeek = null)
{
    /// <summary>
    /// Motor informado cuando el índice por fragmentos no aporta ninguna fuente
    /// (p. ej. expedientes aún sin indexar). Quien llama puede recurrir al RAG anterior.
    /// </summary>
    public const string NoCoverageEngine = "sin-indice";
    /// <summary>Longitud máxima de la respuesta guardada en la bitácora cuando se audita el contenido.</summary>
    public const int AuditAnswerChars = 1000;

    private readonly bool auditContent = options?.Value.AuditContent ?? true;

    /// <param name="hint">Contexto de la conversación para preguntas de seguimiento; la bitácora guarda solo <paramref name="question"/>.</param>
    public async Task<RagQueryResponse> QueryAsync(string question, bool generate = true,
        CancellationToken cancellationToken = default, ConversationHint? hint = null)
    {
        if (string.IsNullOrWhiteSpace(question) || question.Length > 2000)
            throw new InvalidOperationException("La consulta debe tener entre 1 y 2000 caracteres.");
        var trace = new AgentTrace { Engine = "rag-extractive" };
        var timer = Stopwatch.StartNew();
        try
        {
            var response = await AnswerAsync(question, generate, trace, timer, hint, cancellationToken);
            if (!await StillAuthorizedAsync(response.Sources, cancellationToken))
                response = AccessDenied(timer);
            trace.Status = response.Outcome switch
            {
                RagOutcome.AccessDenied => "access_denied",
                RagOutcome.NoCoverage => "no_sources",
                _ => "success"
            };
            if (response.Outcome == RagOutcome.VerificationFailed) trace.ErrorCode = "verification_failed";
            await LogAsync(question, response);
            return response;
        }
        catch (Exception ex)
        {
            trace.Status = "error";
            trace.ErrorCode = AgentObservability.ErrorCode(ex);
            throw;
        }
        finally
        {
            trace.DurationMs = timer.ElapsedMilliseconds;
            await RecordTraceAsync(trace);
        }
    }

    private async Task<RagQueryResponse> AnswerAsync(string question, bool generate, AgentTrace trace,
        Stopwatch timer, ConversationHint? hint, CancellationToken cancellationToken)
    {
        // Solo metadatos de los documentos legibles: los fragmentos y sus vectores los aporta el
        // VectorStore, y el texto de las páginas se carga después, solo de los documentos que se leen.
        var snapshot = await documents.LoadMetadataAsync(cancellationToken);
        var loaded = new HashSet<string>(StringComparer.Ordinal);
        var retrievalQuery = hint?.RetrievalQuery ?? question;
        retrievalQuery = QueryCorrector.Correct(retrievalQuery, snapshot.Documents);
        float[]? queryVector = null;
        if (embedder.Enabled)
        {
            try { queryVector = await embedder.EmbedQueryAsync(retrievalQuery, cancellationToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // El proveedor de embeddings puede estar caído o sin clave. La consulta
                // sigue siendo útil con recuperación léxica; no se tumba el asistente.
                logger.LogWarning("RAG: embeddings no disponibles ({Error}); se usa búsqueda léxica.", ex.GetType().Name);
            }
        }
        var generationQuestion = hint?.GenerationQuestion ?? retrievalQuery;

        // «Resumen», «análisis», «compara…»: síntesis en lenguaje natural de uno o varios documentos.
        var intent = DocumentSynthesis.Detect(question);
        if (intent.Style != AnswerStyle.Default &&
            await SynthesizeAsync(intent, snapshot, loaded, retrievalQuery, queryVector, generationQuestion, generate, trace, timer, hint, cancellationToken)
                is { } synthesis)
            return synthesis;

        IReadOnlyList<RagHit> hits = [];
        // Pregunta de seguimiento: primero se busca en el expediente del que se venía hablando.
        if (hint?.FocusDocumentCode is { } focusCode &&
            snapshot.Documents.FirstOrDefault(document => document.InternalCode.Equals(focusCode, StringComparison.OrdinalIgnoreCase)) is { } focus)
            hits = await RetrieveAsync(retrievalQuery, queryVector, [focus.Id], snapshot, loaded, cancellationToken);
        if (hits.Count == 0)
            hits = await RetrieveAsync(retrievalQuery, queryVector,
                snapshot.Documents.Select(document => document.Id).ToArray(), snapshot, loaded, cancellationToken);
        if (hits.Count == 0)
            return new RagQueryResponse(
                "No hay fuentes suficientes para responder. No se ha consultado ningún servicio externo.",
                [], NoCoverageEngine, timer.ElapsedMilliseconds, RagOutcome.NoCoverage);

        if (!await LoadPagesAsync(snapshot, loaded, hits.Select(hit => hit.Chunk.DocumentId), cancellationToken))
            return AccessDenied(timer);
        var sourcePairs = new List<(SearchHit Hit, RagChunk Chunk, double Score)>();
        foreach (var hit in hits)
        {
            var document = snapshot.Documents.FirstOrDefault(item => item.Id == hit.Chunk.DocumentId);
            if (document is null || document.Pages.All(page => page.PageNumber != hit.Chunk.PageNumber)) continue;
            sourcePairs.Add((new SearchHit(document, hit.Chunk.PageNumber,
                TextAnalysis.Truncate(hit.Chunk.Text, 1500), Math.Clamp((int)Math.Round(hit.Score * 100), 0, 100)), hit.Chunk, hit.Score));
        }
        // Una fuente por página, en el mismo orden que recibe el motor: así las citas [n] coinciden con la lista.
        sourcePairs = sourcePairs.DistinctBy(pair => (pair.Hit.Document.Id, pair.Hit.PageNumber)).ToList();
        if (sourcePairs.Count == 0)
            return new RagQueryResponse("No hay fuentes autorizadas para responder.", [], NoCoverageEngine,
                timer.ElapsedMilliseconds, RagOutcome.NoCoverage);
        // Abstención: si ninguna fuente contiene un término de la pregunta y las
        // similitudes son débiles, es preferible no responder con documentos ajenos.
        var queryTerms = TextAnalysis.Terms(retrievalQuery)
            .Where(term => term.Length >= 3).Distinct(StringComparer.Ordinal).ToArray();
        var lexicalCoverage = sourcePairs.Any(pair =>
        {
            var text = TextAnalysis.Normalize($"{pair.Hit.Document.Title} {pair.Hit.Snippet}");
            return queryTerms.Any(term => text.Contains(term, StringComparison.Ordinal));
        });
        if (!lexicalCoverage && sourcePairs.Max(pair => pair.Score) < 0.55)
            return new RagQueryResponse(
                "No encontré información suficientemente relacionada con esa consulta. Prueba con otro término o el nombre del expediente.",
                [], NoCoverageEngine, timer.ElapsedMilliseconds, RagOutcome.NoCoverage);

        var sourceHits = sourcePairs.Select(pair => pair.Hit).ToList();

        // La respuesta extractiva de respaldo debe ser útil por sí sola: no concatenar
        // todos los candidatos (incluidos los de baja relevancia). Usa las primeras fuentes.
        var extractive = string.Join("\n\n", sourcePairs.Take(3).Select(pair =>
            $"{TextAnalysis.Truncate(pair.Hit.Snippet, 900)}\n[{pair.Hit.Document.InternalCode}, p. {pair.Hit.PageNumber}]"))
            + "\n\nRespuesta extractiva basada en las fuentes más relevantes.";
        var (answer, outcome) = await GenerateVerifiedAsync(generationQuestion, sourceHits, AnswerStyle.Default,
            new AgentAnswer(extractive, sourceHits), generate, trace, snapshot);

        var citations = sourcePairs.Select(pair => new RagCitation(
            pair.Hit.Document.InternalCode, pair.Hit.Document.Title, pair.Hit.PageNumber,
            pair.Chunk.ChunkIndex, pair.Score, TextAnalysis.Truncate(pair.Chunk.Text, 1000))).ToList();
        return new RagQueryResponse(answer.Text, citations, answer.Provider, timer.ElapsedMilliseconds, outcome);
    }

    /// <summary>
    /// Resumen o análisis de uno o varios documentos. Elige los documentos (los nombrados, el de la
    /// conversación o los relacionados con la consulta, más los afines si se piden «relacionados»),
    /// reparte las fuentes entre ellos y pide al motor una respuesta en lenguaje natural. Sin motor,
    /// o si la verificación falla, redacta un resumen extractivo legible. Devuelve null si no
    /// encuentra documentos con texto, para seguir por la vía normal.
    /// </summary>
    /// <summary>
    /// Retrieval normal o respaldo léxico. Sin embeddings válidos la app sigue
    /// respondiendo con LocalSearch; así no se cae al agente local por una credencial.
    /// </summary>
    private async Task<IReadOnlyList<RagHit>> RetrieveAsync(string query, float[]? queryVector,
        IReadOnlyCollection<string> documentIds, AppSnapshot snapshot, HashSet<string> loaded, CancellationToken cancellationToken)
    {
        if (queryVector is not null)
            return await retriever.RetrieveAsync(query, queryVector, documentIds, cancellationToken);
        // Respaldo léxico (sin embeddings): necesita el texto de todos los documentos del ámbito.
        var allowed = documentIds.ToHashSet(StringComparer.Ordinal);
        // Si alguno dejó de ser legible se queda sin páginas y LocalSearch no lo encuentra.
        await LoadPagesAsync(snapshot, loaded, allowed, cancellationToken);
        var topK = Math.Clamp(options?.Value.TopK ?? 8, 1, 50);
        return LocalSearch.Search(snapshot.Documents.Where(document => allowed.Contains(document.Id)), query, exact: false, minimum: 1)
            .Take(topK)
            .Select(hit =>
            {
                var page = hit.Document.Pages.FirstOrDefault(item => item.PageNumber == hit.PageNumber);
                var text = page?.ExtractedText ?? hit.Snippet;
                var chunk = new RagChunk($"{hit.Document.Id}:{hit.PageNumber}:lexical", hit.Document.Id,
                    hit.Document.InternalCode, "documents", hit.PageNumber, hit.PageNumber, 0, text.Length, text,
                    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
                return new RagHit(chunk, hit.Score / 100d);
            })
            .ToList();
    }

    private async Task<RagQueryResponse?> SynthesizeAsync(AnswerIntent intent, AppSnapshot snapshot, HashSet<string> loaded, string retrievalQuery,
        float[]? queryVector, string generationQuestion, bool generate, AgentTrace trace, Stopwatch timer,
        ConversationHint? hint, CancellationToken cancellationToken)
    {
        var readable = snapshot.Documents;
        // Para elegir documentos, el tema pesa más que la intención: «resumen completo de
        // Mesopotamia» debe buscar «Mesopotamia», no fragmentos que contengan «resumen».
        var topicQuery = DocumentSynthesis.Subject(retrievalQuery);
        var searchQuery = string.IsNullOrWhiteSpace(topicQuery) ? retrievalQuery : topicQuery;
        float[]? searchVector = queryVector;
        if (!string.Equals(searchQuery, retrievalQuery, StringComparison.Ordinal) && embedder.Enabled)
        {
            try { searchVector = await embedder.EmbedQueryAsync(searchQuery, cancellationToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("RAG: embeddings no disponibles para la síntesis ({Error}); búsqueda léxica.", ex.GetType().Name);
                searchVector = null;
            }
        }
        DocumentItem? Find(string code) => readable.FirstOrDefault(document => document.InternalCode.Equals(code, StringComparison.OrdinalIgnoreCase));
        var targets = new List<DocumentItem>();
        var hitsByDocument = new Dictionary<string, IReadOnlyList<RagHit>>(StringComparer.Ordinal);
        var overviewTotal = 0;
        void Remember(IEnumerable<RagHit> hits)
        {
            foreach (var group in hits.GroupBy(hit => hit.Chunk.DocumentId))
                hitsByDocument[group.Key] = (hitsByDocument.GetValueOrDefault(group.Key) ?? []).Concat(group).OrderByDescending(hit => hit.Score).ToList();
        }

        targets.AddRange(intent.Codes.Select(Find).Where(document => document is not null).Select(document => document!));
        if (targets.Count == 0 && intent.Bare && hint?.FocusDocumentCode is { } focusCode && Find(focusCode) is { } focus)
            targets.Add(focus);

        if (targets.Count > 0 && !intent.Bare)
            Remember(await RetrieveAsync(searchQuery, searchVector, targets.Select(document => document.Id).ToArray(), snapshot, loaded, cancellationToken));
        else if (targets.Count == 0 && !intent.Bare)
        {
            var hits = await RetrieveAsync(searchQuery, searchVector, readable.Select(document => document.Id).ToArray(), snapshot, loaded, cancellationToken);
            Remember(hits);
            var ranked = DocumentSynthesis.RankDocuments(hits,
                intent.MultiDocument ? DocumentSynthesis.MaxDocuments : 3,
                intent.MultiDocument ? DocumentSynthesis.RelatedThreshold : 0.8);
            targets.AddRange(ranked.Select(id => readable.First(document => document.Id == id)));
            // Si el umbral relativo es demasiado exigente pero el retrieval sí encontró
            // páginas relevantes, no perdemos la síntesis: usamos los documentos de los
            // mejores hits como respaldo.
            if (targets.Count == 0 && hits.Count > 0)
            {
                targets.AddRange(hits
                    .Select(hit => readable.FirstOrDefault(document => document.Id == hit.Chunk.DocumentId))
                    .Where(document => document is not null)
                    .Select(document => document!)
                    .DistinctBy(document => document.Id)
                    .Take(intent.MultiDocument ? DocumentSynthesis.MaxDocuments : 3));
            }
        }
        if (targets.Count == 0 && intent.Bare)
        {
            // «Resumen» sin tema ni conversación previa: visión general de lo más reciente.
            targets.AddRange(readable.OrderByDescending(document => document.UploadDate).Take(DocumentSynthesis.MaxDocuments));
            overviewTotal = readable.Count;
        }
        if (targets.Count == 0) return null;

        // «…y sus relacionados»: añade los documentos más parecidos al primero.
        if (intent.WantsRelated && targets.Count < DocumentSynthesis.MaxDocuments && overviewTotal == 0)
        {
            var seed = targets[0];
            var seedText = TextAnalysis.Truncate($"{seed.Title}. {seed.ExecutiveSummary} {string.Join(", ", seed.Keywords)}", 1500);
            var others = readable.Where(document => targets.All(target => target.Id != document.Id)).Select(document => document.Id).ToArray();
            if (others.Length > 0)
            {
                float[]? seedVector = null;
                if (embedder.Enabled)
                {
                    try { seedVector = await embedder.EmbedQueryAsync(seedText, cancellationToken); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogWarning("RAG: embeddings no disponibles para relacionados ({Error}); búsqueda léxica.",
                            ex.GetType().Name);
                    }
                }
                var related = await RetrieveAsync(seedText, seedVector, others, snapshot, loaded, cancellationToken);
                Remember(related);
                targets.AddRange(DocumentSynthesis.RankDocuments(related, DocumentSynthesis.MaxDocuments - targets.Count, 0.75)
                    .Select(id => readable.First(document => document.Id == id)));
            }
        }

        if (!await LoadPagesAsync(snapshot, loaded, targets.Select(document => document.Id), cancellationToken))
            return AccessDenied(timer);
        var sources = DocumentSynthesis.SelectSources(targets, hitsByDocument);
        if (sources.Count == 0) return null;
        targets = targets.Where(document => sources.Any(source => source.Document.Id == document.Id)).ToList();

        var included = string.Join("; ", targets.Select(document => $"{document.InternalCode} ({document.Title})"));
        var question = TextAnalysis.Truncate(
            (intent.Bare && overviewTotal > 0 ? "Haz un resumen general de estos documentos." : generationQuestion) +
            $"\n\nDocumentos incluidos: {included}.", 2000);
        var label = intent.Style == AnswerStyle.Analysis ? "análisis" : "resumen";
        var extractive = new AgentAnswer(DocumentSynthesis.Compose(intent.Style, targets, sources, overviewTotal), sources,
            $"Extractivo local · {label}");
        if (generate && langGraph is not null &&
            await langGraph.TryGenerateAsync(question, sources, snapshot, intent.Style, cancellationToken) is { } graphAnswer)
        {
            trace.Engine = "rag-langgraph";
            trace.Model = TextAnalysis.Truncate(graphAnswer.Provider, 200);
            var graphCitations = graphAnswer.Sources
                .DistinctBy(source => (source.Document.Id, source.PageNumber))
                .Select(source => new RagCitation(source.Document.InternalCode, source.Document.Title,
                    source.PageNumber, 0, source.Score / 100d, source.Snippet)).ToList();
            return new RagQueryResponse(graphAnswer.Text, graphCitations, graphAnswer.Provider,
                timer.ElapsedMilliseconds, RagOutcome.Generated);
        }
        var (answer, outcome) = await GenerateVerifiedAsync(question, sources, intent.Style, extractive, generate, trace, snapshot);

        var citations = sources.Select(source => new RagCitation(source.Document.InternalCode, source.Document.Title,
            source.PageNumber, 0, source.Score / 100d, source.Snippet)).ToList();
        return new RagQueryResponse(answer.Text, citations, answer.Provider, timer.ElapsedMilliseconds, outcome);
    }

    /// <summary>
    /// Rellena PagesJson de los documentos de la instantánea (cargada sin texto) que aún no lo tengan.
    /// Devuelve false si alguno dejó de ser legible desde la primera carga: ese documento se queda
    /// sin páginas, así que tampoco podría aportar fuentes ni superar la verificación.
    /// </summary>
    private async Task<bool> LoadPagesAsync(AppSnapshot snapshot, HashSet<string> loaded, IEnumerable<string> ids,
        CancellationToken cancellationToken)
    {
        var missing = ids.Where(loaded.Add).ToList();
        if (missing.Count == 0) return true;
        var pages = await documents.LoadPagesAsync(missing, cancellationToken);
        foreach (var document in snapshot.Documents)
            if (pages.TryGetValue(document.Id, out var json)) document.PagesJson = json;
        return pages.Count == missing.Count;
    }

    private static RagQueryResponse AccessDenied(Stopwatch timer) => new(
        "No se muestran resultados: tu acceso a una de las fuentes cambió durante la consulta.",
        [], "acceso-denegado", timer.ElapsedMilliseconds, RagOutcome.AccessDenied);

    private async Task<bool> StillAuthorizedAsync(IReadOnlyList<RagCitation> sources, CancellationToken cancellationToken)
    {
        if (sources.Count == 0) return true;
        // Revalidación al final de la consulta (los permisos pueden cambiar mientras se genera):
        // basta con releer el actor y los documentos citados, no todo el corpus.
        var current = await documents.LoadReadableSubsetAsync(codes: sources.Select(source => source.DocumentCode));
        var byCode = current.Documents.ToDictionary(document => document.InternalCode, StringComparer.OrdinalIgnoreCase);
        return sources.All(source =>
            byCode.TryGetValue(source.DocumentCode, out var document) && Permissions.CanRead(current.Actor, document));
    }

    /// <summary>
    /// Genera con el motor activo y verifica con AG-02. Si no hay motor, falla o la verificación
    /// no pasa, devuelve la respuesta extractiva ya preparada.
    /// </summary>
    private async Task<(AgentAnswer Answer, string Outcome)> GenerateVerifiedAsync(string question, List<SearchHit> sources,
        AnswerStyle style, AgentAnswer extractive, bool generate, AgentTrace trace, AppSnapshot snapshot)
    {
        var answer = extractive;
        var outcome = RagOutcome.Extractive;
        if (generate)
        {
            await assistant.EnsureLoadedAsync();
            var profile = assistant.Active;
            var engine = profile.Engine.ToLowerInvariant();
            try
            {
                if (engine == "opencode" && opencode is not null)
                {
                    trace.Engine = "rag-opencode";
                    trace.Model = TextAnalysis.Truncate($"{profile.ProviderId}/{profile.ModelId} ({profile.Agent})", 200);
                    answer = await AiCallGuard.RunAsync(aiGovernance,
                        CallContext("opencode", profile.ProviderId, profile.ModelId, profile, style, question, sources, trace.Id),
                        () => opencode.GenerateAsync(question, sources, profile.ProviderId, profile.ModelId, profile.Agent, style));
                    outcome = RagOutcome.Generated;
                }
                else if (engine == "deepseek" && deepSeek is { Enabled: true })
                {
                    trace.Engine = "rag-deepseek";
                    trace.Model = TextAnalysis.Truncate($"deepseek/{profile.ModelId} (API directa)", 200);
                    answer = await AiCallGuard.RunAsync(aiGovernance,
                        CallContext("deepseek", "deepseek", profile.ModelId, profile, style, question, sources, trace.Id),
                        () => deepSeek.GenerateAsync(question, sources, style));
                    outcome = RagOutcome.Generated;
                }
            }
            catch (AiQuotaExceededException quota)
            {
                // Presupuesto o cuota agotados: no se llamó al proveedor; se responde sin modelo.
                logger.LogWarning("RAG: {Code} ({Kind}).", AiQuotaExceededException.Code, quota.Kind);
                trace.ErrorCode = AgentObservability.ErrorCode(quota);
                outcome = RagOutcome.EngineFallback;
                answer = extractive with
                {
                    Text = $"{extractive.Text}\n\n{quota.Message} Se muestra la respuesta extractiva sin consultar al modelo.",
                    Provider = "extractivo · presupuesto de IA"
                };
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not UnauthorizedAccessException)
            {
                logger.LogWarning("RAG: el motor falló ({Error}: {Message}); se devuelve extractivo.", ex.GetType().Name, ex.Message);
                trace.ErrorCode = AgentObservability.ErrorCode(ex);
                outcome = RagOutcome.EngineFallback;
                answer = extractive;
            }

            if (outcome == RagOutcome.EngineFallback && engine == "opencode" && deepSeek is { Enabled: true })
            {
                try
                {
                    var fallback = assistant.Profiles.FirstOrDefault(candidate => candidate.Engine == "deepseek");
                    answer = await AiCallGuard.RunAsync(aiGovernance,
                        CallContext("deepseek", "deepseek", deepSeek.Model, fallback, style, question, sources, trace.Id),
                        () => deepSeek.GenerateAsync(question, sources, style));
                    outcome = RagOutcome.Generated;
                    trace.Engine = "rag-deepseek";
                    trace.Model = TextAnalysis.Truncate($"deepseek/{deepSeek.Model} (respaldo de OpenCode)", 200);
                    logger.LogInformation("RAG: OpenCode falló; respondió DeepSeek directo como respaldo.");
                }
                catch (Exception ex) when (ex is not OperationCanceledException and not UnauthorizedAccessException)
                {
                    logger.LogWarning("RAG: el respaldo DeepSeek también falló ({Error}: {Message}).", ex.GetType().Name, ex.Message);
                    answer = extractive;
                }
            }
        }

        if (outcome == RagOutcome.Generated)
        {
            trace.InputTokens = answer.InputTokens;
            trace.OutputTokens = answer.OutputTokens;
            if (!AgentVerifier.Verify(answer, snapshot.Documents, snapshot.Actor).IsValid)
            {
                answer = extractive with
                {
                    Text = extractive.Text + "\n\nLa respuesta generada no superó la verificación de citas. Se muestra la extractiva.",
                    Provider = "extractivo · verificación AG-02"
                };
                outcome = RagOutcome.VerificationFailed;
            }
        }
        return (answer, outcome);
    }

    /// <summary>Contexto de consumo de IA: una función por tipo de respuesta para el desglose del panel.</summary>
    private AiCallContext CallContext(string engine, string provider, string model, AssistantProfile? profile, AnswerStyle style,
        string question, IReadOnlyList<SearchHit> sources, string traceId) =>
        new(style switch { AnswerStyle.Summary => "assistant_summary", AnswerStyle.Analysis => "assistant_analysis", _ => "assistant_rag" },
            engine, provider, model, $"assistant.rag.{style.ToString().ToLowerInvariant()}", AssistantPrompt.For(style),
            question + "\n" + string.Join("\n", sources.Take(DocumentSynthesis.MaxSources).Select(source => source.Snippet)),
            aiGovernance?.ResolvePricing(engine, provider, model, profile) ?? AiPricing.Free,
            style == AnswerStyle.Default ? 1000 : 1200, nameof(AgentTrace), traceId);

    /// <summary>
    /// Detalle JSON del evento RAG_QUERY. Con <paramref name="auditContent"/> desactivado no guarda
    /// la pregunta ni la respuesta: solo un hash (para agrupar repeticiones) y la longitud.
    /// </summary>
    public static string AuditDetails(string question, RagQueryResponse response, bool auditContent)
    {
        var sources = response.Sources.Select(source => new
        {
            source.DocumentCode, source.PageNumber, source.ChunkIndex, source.Score
        }).ToList();
        double? topScore = response.Sources.Count == 0 ? null : Math.Round(response.Sources.Max(source => source.Score), 4);
        object details = auditContent
            ? new
            {
                query = question,
                answer = TextAnalysis.Truncate(response.Answer, AuditAnswerChars),
                engine = response.Engine,
                outcome = response.Outcome,
                latencyMs = response.LatencyMs,
                topScore,
                sources
            }
            : new
            {
                queryHash = QueryHash(question),
                queryLength = question.Length,
                engine = response.Engine,
                outcome = response.Outcome,
                latencyMs = response.LatencyMs,
                topScore,
                sources
            };
        return JsonSerializer.Serialize(details, Catalog.Json);
    }

    /// <summary>Hash corto y estable de la pregunta normalizada; permite contar repeticiones sin guardar el texto.</summary>
    public static string QueryHash(string question) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(RagObservatory.NormalizeQuestion(question))))[..16];

    private async Task LogAsync(string question, RagQueryResponse response)
    {
        try
        {
            await documents.LogRagQueryAsync(AuditDetails(question, response, auditContent));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("RAG: no se pudo registrar la consulta ({Error}).", ex.GetType().Name);
        }
    }

    private async Task RecordTraceAsync(AgentTrace trace)
    {
        if (observability is null) return;
        try
        {
            await observability.RecordAsync(trace);
        }
        catch (InvalidOperationException)
        {
            // AgentObservability ya registró la categoría del error; no se rompe la respuesta al usuario.
        }
    }
}

using DocuSearch.Services.Rag;

namespace DocuSearch.Tests.Agents;

/// <summary>Inspector del índice RAG: cobertura, modelo y antigüedad de los fragmentos.</summary>
public sealed class RagIndexInspectorTests
{
    private const string Model = "multilingual-e5-large";
    private static readonly DateTimeOffset IndexedAt = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private static DocumentItem Doc(string code, params int[] textPages) => new()
    {
        InternalCode = code, Title = code, Department = "Tecnología & TI", Confidentiality = "Uso Interno",
        Pages = textPages.Select(page => new DocumentPage(page, $"Texto de la página {page}", "", [])).ToList()
    };

    private static readonly DocumentItem Ok = Doc("RAG-OK", 1, 2);
    private static readonly DocumentItem Gap = Doc("RAG-GAP", 1, 2, 3);
    private static readonly DocumentItem Missing = Doc("RAG-MISSING", 1);
    private static readonly DocumentItem OtherModel = Doc("RAG-MODEL", 1);
    private static readonly DocumentItem NoModel = Doc("RAG-NOMODEL", 1);
    private static readonly DocumentItem Stale = Doc("RAG-STALE", 1);
    private static readonly DocumentItem Scanned = ScannedDoc();
    private static readonly List<DocumentItem> Documents = [Ok, Gap, Missing, OtherModel, NoModel, Stale, Scanned];

    private static readonly List<RagPageStat> Stats =
    [
        new(Ok.Id, 1, Model, 1024, 2, IndexedAt), new(Ok.Id, 2, Model, 1024, 1, IndexedAt),
        new(Gap.Id, 1, Model, 1024, 1, IndexedAt),
        new(OtherModel.Id, 1, "nomic-embed-text", 768, 3, IndexedAt),
        new(NoModel.Id, 1, "", 1024, 2, IndexedAt),
        new(Stale.Id, 1, Model, 1024, 1, IndexedAt)
    ];
    private static readonly Dictionary<string, DateTimeOffset> Changes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RAG-OK"] = IndexedAt.AddMinutes(-1),
        ["RAG-STALE"] = IndexedAt.AddDays(2)
    };
    private static readonly HashSet<string> PageIndexed = Documents.Where(document => document != Gap).Select(document => document.Id).ToHashSet();
    private static readonly RagIndexReport Index = RagIndexInspector.Analyze(Documents, Stats, Changes, PageIndexed, Model, 1024);

    private static DocumentItem ScannedDoc()
    {
        var scanned = Doc("RAG-SCAN");
        scanned.Pages = [new DocumentPage(1, "   ", "", [])];
        return scanned;
    }

    private static IEnumerable<InspectionFinding> Findings(string code) => Index.Findings.Where(finding => finding.DocumentCode == code);

    [Fact]
    public void Expediente_con_texto_sin_fragmentos_es_un_error()
    {
        Assert.Contains(Findings("RAG-MISSING"), finding => finding.Kind == "rag-missing" && finding.Severity == "error");
        Assert.Contains(Missing.Id, Index.ReindexDocumentIds);
    }

    [Fact]
    public void Lista_las_paginas_sin_fragmentos_y_el_indice_por_pagina_ausente()
    {
        Assert.Contains("2, 3", Findings("RAG-GAP").Single(finding => finding.Kind == "rag-page-gap").Detail);
        Assert.Contains(Findings("RAG-GAP"), finding => finding.Kind == "page-index-missing");
    }

    [Fact]
    public void Modelo_o_dimensiones_distintos_es_error_y_sin_modelo_es_informativo()
    {
        var other = Findings("RAG-MODEL").Single(finding => finding.Kind == "rag-model");
        Assert.Equal("error", other.Severity);
        Assert.Contains("nomic-embed-text/768", other.Detail);
        Assert.Equal("info", Findings("RAG-NOMODEL").Single(finding => finding.Kind == "rag-model").Severity);
    }

    [Fact]
    public void Detecta_indice_anterior_al_ultimo_cambio_de_texto()
    {
        Assert.Contains(Findings("RAG-STALE"), finding => finding.Kind == "rag-stale");
        Assert.Empty(Findings("RAG-OK"));
    }

    [Fact]
    public void Un_escaneado_sin_texto_no_da_falso_positivo_ni_cuenta_como_indexable()
    {
        Assert.Empty(Findings("RAG-SCAN"));
        Assert.Equal((6, 5, 7), (Index.IndexableDocuments, Index.IndexedDocuments, Index.TotalDocuments));
        Assert.Equal((9, 6, 10), (Index.TextPages, Index.CoveredPages, Index.TotalChunks));
        Assert.Equal("error", Index.Findings[0].Severity);
    }

    [Fact]
    public void Recomienda_reindexar_y_queda_correcto_sin_hallazgos()
    {
        Assert.Equal(5, Index.ReindexDocumentIds.Count);
        Assert.DoesNotContain(Ok.Id, Index.ReindexDocumentIds);
        Assert.Contains("Reindexa 5", Index.Recommendation);
        var healthy = RagIndexInspector.Analyze([Ok], Stats, Changes, PageIndexed, Model, 1024);
        Assert.Empty(healthy.Findings);
        Assert.StartsWith("Índice correcto", healthy.Recommendation);
        Assert.Contains("desactivados",
            RagIndexInspector.Analyze([Ok], Stats, null, null, Model, 1024, embeddingsEnabled: false).Recommendation);
    }

    [Fact]
    public void Un_escaneado_con_fragmentos_antiguos_se_marca_como_desfasado()
    {
        var report = RagIndexInspector.Analyze([Scanned], [new(Scanned.Id, 1, Model, 1024, 4, IndexedAt)], null, null, Model, 1024);
        Assert.Equal("rag-stale", Assert.Single(report.Findings).Kind);
        Assert.Equal(Scanned.Id, Assert.Single(report.ReindexDocumentIds));
    }
}

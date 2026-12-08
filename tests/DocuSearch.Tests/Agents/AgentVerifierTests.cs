namespace DocuSearch.Tests.Agents;

/// <summary>AG-02: verificador determinista de citas, fuentes y páginas.</summary>
public sealed class AgentVerifierTests
{
    private static readonly DocumentItem Document = new()
    {
        InternalCode = "VER-2026-0001", Title = "Contrato de verificación", Author = "Pruebas",
        Department = "Tecnología & TI", Confidentiality = "Uso Interno",
        Pages = [new DocumentPage(1, "El contrato garantiza un SLA del 99.99%.", "SLA 99.99% del contrato.", [])]
    };
    private static readonly DocumentItem Secret = new()
    {
        InternalCode = "VER-2026-SECRET", Title = "Documento secreto de verificación", Author = "Pruebas",
        Department = "Legal & Contratos", Confidentiality = "Estrictamente Secreto",
        Pages = [new DocumentPage(1, "Contenido estrictamente secreto.", "Contenido reservado.", [])]
    };
    private static readonly List<DocumentItem> Documents = [Document, Secret];
    private static readonly SearchHit ValidSource = Source("El contrato garantiza un SLA del 99.99%.");

    private static SearchHit Source(string snippet) => new(Document, 1, snippet, 100);

    private static VerificationResult Verify(AgentAnswer answer, AppUser? user = null) =>
        AgentVerifier.Verify(answer, Documents, user ?? TestData.Admin);

    private static void AssertIssue(VerificationResult result, VerificationCode code)
    {
        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == code);
    }

    [Fact]
    public void Acepta_respuesta_con_fuente_y_pagina_reales()
    {
        var result = Verify(new AgentAnswer("El SLA es 99.99%.", [ValidSource]));
        Assert.True(result.IsValid, string.Join(",", result.Issues.Select(issue => issue.Code)));
    }

    [Fact]
    public void Rechaza_respuesta_vacia_o_demasiado_larga()
    {
        AssertIssue(Verify(new AgentAnswer(" ", [ValidSource])), VerificationCode.Empty);
        AssertIssue(Verify(new AgentAnswer(new string('a', AgentVerifier.MaxAnswerLength + 1), [ValidSource])), VerificationCode.TooLong);
    }

    [Fact]
    public void Exige_al_menos_una_cita() =>
        AssertIssue(Verify(new AgentAnswer("Respuesta sin fuentes", [])), VerificationCode.NoCitations);

    [Fact]
    public void Rechaza_fuentes_no_autorizadas()
    {
        var page = Secret.Pages[0];
        var answer = new AgentAnswer("x", [new SearchHit(Secret, page.PageNumber, page.ExtractedText, 100)]);
        AssertIssue(Verify(answer, TestData.Consultant), VerificationCode.UnauthorizedSource);
    }

    [Fact]
    public void Rechaza_paginas_inexistentes() =>
        AssertIssue(Verify(new AgentAnswer("x", [new SearchHit(Document, 2, "texto", 100)])), VerificationCode.PageMissing);

    [Fact]
    public void Rechaza_pares_documento_pagina_duplicados() =>
        AssertIssue(Verify(new AgentAnswer("x", [ValidSource, ValidSource])), VerificationCode.DuplicatePair);

    [Fact]
    public void Rechaza_texto_citado_que_no_consta_en_la_pagina() =>
        AssertIssue(Verify(new AgentAnswer("x", [Source("texto inexistente zzz")])), VerificationCode.TextNotInPage);

    [Fact]
    public void Acepta_el_resumen_extractivo_de_la_pagina_como_evidencia()
    {
        var result = Verify(new AgentAnswer("x", [new SearchHit(Document, 1, "SLA 99.99% del contrato.", 100)]));
        Assert.True(result.IsValid, string.Join(",", result.Issues.Select(issue => issue.Code)));
    }

    [Fact]
    public void Informa_duplicados_por_SHA256()
    {
        var duplicates = AgentVerifier.FindDuplicateDocuments([
            new DocumentItem { InternalCode = "DUP-A", Sha256Hash = "abc" },
            new DocumentItem { InternalCode = "DUP-B", Sha256Hash = "abc" }
        ]);
        var duplicate = Assert.Single(duplicates);
        Assert.Equal(["DUP-A", "DUP-B"], duplicate.DocumentCodes);
    }

    [Fact]
    public void Normaliza_citas_1_a_N_y_rechaza_fuera_de_rango()
    {
        Assert.True(AgentVerifier.TryNormalizeCitations([2, 1, 2], 2, out var normalized, out var okCode));
        Assert.Equal(VerificationCode.Ok, okCode);
        Assert.Equal([2, 1], normalized);
        Assert.False(AgentVerifier.TryNormalizeCitations([0], 2, out _, out var badCode));
        Assert.Equal(VerificationCode.BadCitation, badCode);
        Assert.False(AgentVerifier.TryNormalizeCitations([], 2, out _, out var emptyCode));
        Assert.Equal(VerificationCode.NoCitations, emptyCode);
    }
}

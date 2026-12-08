namespace DocuSearch.Tests.Agents;

/// <summary>AG-05: resumen determinista de riesgos de la bitácora.</summary>
public sealed class AuditInspectorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly List<AuditEvent> Events = BuildEvents();
    private static readonly AuditRiskReport Report = AuditInspector.Analyze(Events, Now.AddDays(-30), Now);

    private static AuditEvent Row(string action, string status, DateTimeOffset timestamp) => new()
    {
        Action = action, Status = status, TimestampUTC = timestamp, UserName = "tester",
        UserRole = "gestor_documental", Details = "Evento de prueba"
    };

    private static List<AuditEvent> BuildEvents()
    {
        var events = new List<AuditEvent>();
        for (var index = 0; index < 5; index++) events.Add(Row("LOGIN_FAILED", "DENEGADO", Now.AddDays(-1)));
        for (var index = 0; index < 3; index++) events.Add(Row("ACCESS_DENIED", "DENEGADO", Now.AddDays(-2)));
        events.Add(Row("INTEGRITY_MISMATCH", "ADVERTENCIA", Now.AddDays(-3)));
        events.Add(Row("UPDATE_USER", "EXITOSO", Now.AddDays(-4)));
        events.Add(Row("LOGIN", "EXITOSO", Now.AddDays(-5)));
        events.Add(Row("DOWNLOAD", "EXITOSO", Now.AddDays(-20)));
        events.Add(Row("DELETE", "EXITOSO", Now.AddDays(-25)));
        events.Add(Row("DOWNLOAD", "EXITOSO", Now.AddDays(-60)));
        return events;
    }

    [Fact]
    public void Cuenta_eventos_de_riesgo_del_periodo()
    {
        Assert.Equal(13, Report.TotalEvents);
        Assert.Equal(5, Report.FailedLogins);
        Assert.Equal(3, Report.AccessDenied);
        Assert.Equal(1, Report.IntegrityMismatches);
        Assert.Equal(1, Report.AdminChanges);
        Assert.Equal(1, Report.Downloads);
        Assert.Equal(1, Report.Deletions);
    }

    [Fact]
    public void Genera_alertas_de_integridad_fuerza_bruta_y_accesos_denegados()
    {
        Assert.Contains(Report.Alerts, alert => alert.Severity == "error" && alert.Title.Contains("Integridad"));
        Assert.Contains(Report.Alerts, alert => alert.Severity == "warning" && alert.Title.Contains("inicio de sesión"));
        Assert.Contains(Report.Alerts, alert => alert.Severity == "warning" && alert.Title.Contains("Accesos denegados"));
    }

    [Fact]
    public void Resume_las_acciones_mas_frecuentes()
    {
        Assert.NotEmpty(Report.TopActions);
        Assert.Equal("LOGIN_FAILED", Report.TopActions[0].Action);
        Assert.Equal(5, Report.TopActions[0].Count);
    }

    [Fact]
    public void Respeta_el_periodo_consultado()
    {
        var week = AuditInspector.Analyze(Events, Now.AddDays(-7), Now);
        Assert.Equal(11, week.TotalEvents);
        Assert.Equal(0, week.Downloads);
        Assert.Equal(0, week.Deletions);
    }

    [Fact]
    public void Informe_vacio_sin_eventos()
    {
        var empty = AuditInspector.Analyze([], Now.AddDays(-30), Now);
        Assert.Equal(0, empty.TotalEvents);
        Assert.Empty(empty.Alerts);
        Assert.Empty(empty.TopActions);
    }
}

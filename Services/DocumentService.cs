using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using DocuSearch.Data;
using DocuSearch.Models;
using DocuSearch.Services.Rag;
using Microsoft.EntityFrameworkCore;

namespace DocuSearch.Services;

public sealed class DocumentService(IDbContextFactory<AppDbContext> factory, LocalSession session, PdfProcessor processor,
    EmbeddingIndexer? indexer = null, ILogger<DocumentService>? logger = null, PineconeSyncService? pinecone = null,
    RagIngestionService? rag = null, ApprovalService? approvals = null)
{
    private async Task<AppUser> ActorAsync(AppDbContext db)
    {
        if (!session.IsAuthenticated)
            throw new UnauthorizedAccessException("No hay una sesión autenticada. Inicia sesión para continuar.");
        // Al aplicar una solicitud aprobada se actúa como quien la pidió, revalidando que siga activo.
        var userId = ApprovalContext.Current?.RequesterId ?? session.UserId;
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId && u.Status == "Activo")
            ?? throw new UnauthorizedAccessException("El usuario autenticado no existe o está inactivo. Vuelve a iniciar sesión.");
    }

    /// <summary>
    /// Doble control: si la acción es sensible y está activado, registra la solicitud y lanza
    /// <see cref="ApprovalPendingException"/> sin aplicar nada. Llamar tras comprobar permisos.
    /// </summary>
    private async Task GateAsync(string action, string entityType, string entityId, string label, object payload, string summary)
    {
        if (approvals is null || !approvals.Requires(action)) return;
        await approvals.RequestAsync(action, entityType, entityId, label, payload, summary);
    }

    private static IQueryable<DocumentItem> Readable(AppDbContext db, AppUser actor)
    {
        var levels = Permissions.ReadableLevels(actor);
        return db.Documents.Where(d => levels.Contains(d.Confidentiality) &&
            (actor.Role != "admin_depto" || d.Department == actor.Department));
    }

    private static void Audit(AppDbContext db, AppUser user, string action, string details, string? code = null, string status = "EXITOSO") =>
        db.Audit.Add(new AuditEvent
        {
            UserName = user.Name, UserRole = user.Role, Action = action,
            Details = ApprovalContext.Current is { } approved
                ? $"{details} · Aprobado por {approved.ApproverName} (solicitud {approved.ApprovalId[..8]})."
                : details,
            DocumentCode = code ?? "SYSTEM", Status = status
        });

    private async Task RequireAsync(AppDbContext db, AppUser actor, bool permitted, string operation)
    {
        if (permitted) return;
        // La denegación debe sobrevivir al rollback de la operación que se rechaza.
        await using var auditDb = await factory.CreateDbContextAsync();
        Audit(auditDb, actor, "ACCESS_DENIED", $"Operación denegada: {operation}", status: "DENEGADO");
        await auditDb.SaveChangesAsync();
        throw new UnauthorizedAccessException("Tu perfil no tiene permiso para esta operación.");
    }

    private static void Validate(object value) => Validator.ValidateObject(value, new ValidationContext(value), true);
    private static void ValidateDocument(DocumentItem value)
    {
        Validate(value);
        if (!Catalog.Categories.Contains(value.Category) || !Catalog.Levels.Contains(value.Confidentiality))
            throw new ValidationException("Categoría o confidencialidad inválida.");
        if (value.Keywords is null || value.Tags is null || value.Keywords.Length > 100 || value.Tags.Length > 100 ||
            value.Keywords.Concat(value.Tags).Any(x => x is null || x.Length > 200))
            throw new ValidationException("Se admiten hasta 100 palabras y etiquetas de 200 caracteres.");
    }

    /// <summary>Instantánea completa para la interfaz (documentos, vectores, directorio y bitácora).</summary>
    public Task<AppSnapshot> LoadAsync() => LoadAsync(SnapshotParts.All);

    /// <summary>
    /// Instantánea con solo las partes pedidas. Los documentos legibles y el actor siempre se cargan;
    /// las partes omitidas llegan vacías (sin vectores por página, usuarios, departamentos o bitácora).
    /// </summary>
    public async Task<AppSnapshot> LoadAsync(SnapshotParts parts)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var documents = await Readable(db, actor).AsNoTracking().OrderByDescending(d => d.UploadDate).ToListAsync();
        if (parts.HasFlag(SnapshotParts.PageVectors) && documents.Count > 0)
            await AttachPageVectorsAsync(db, documents);
        return new(actor, documents,
            parts.HasFlag(SnapshotParts.Directory) ? await db.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync() : [],
            parts.HasFlag(SnapshotParts.Directory) ? await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync() : [],
            parts.HasFlag(SnapshotParts.Audit) && Permissions.CanAudit(actor)
                ? await db.Audit.AsNoTracking().OrderByDescending(a => a.TimestampUTC).Take(1000).ToListAsync()
                : []);
    }

    /// <summary>
    /// Actor actual y, de los documentos indicados por id o código, los que sigue pudiendo leer.
    /// Sirve para revalidar permisos al final de una consulta sin recargar todo el corpus.
    /// </summary>
    public async Task<AppSnapshot> LoadReadableSubsetAsync(IEnumerable<string>? ids = null, IEnumerable<string>? codes = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var idList = ids?.Distinct(StringComparer.Ordinal).ToList() ?? [];
        var codeList = codes?.Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? [];
        var documents = idList.Count == 0 && codeList.Count == 0
            ? []
            : await Readable(db, actor).AsNoTracking()
                .Where(d => idList.Contains(d.Id) || codeList.Contains(d.InternalCode))
                .ToListAsync();
        return new(actor, documents, [], [], []);
    }

    /// <summary>
    /// Actor y documentos legibles <b>sin texto</b>: PagesJson y NotesJson llegan como "[]".
    /// Para el RAG, que elige documentos por metadatos y vectores y solo necesita el texto de
    /// los ganadores (ver <see cref="LoadPagesAsync"/>). No usar si el llamador lee Pages o Notes.
    /// </summary>
    public async Task<AppSnapshot> LoadMetadataAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var actor = await ActorAsync(db);
        var documents = await Readable(db, actor).AsNoTracking()
            .OrderByDescending(d => d.UploadDate)
            .Select(d => new DocumentItem
            {
                Id = d.Id, InternalCode = d.InternalCode, Title = d.Title, Author = d.Author,
                Department = d.Department, Category = d.Category, UploadDate = d.UploadDate,
                Version = d.Version, Confidentiality = d.Confidentiality, OcrStatus = d.OcrStatus,
                Sha256Hash = d.Sha256Hash, FileSizeBytes = d.FileSizeBytes, PageCount = d.PageCount,
                ExecutiveSummary = d.ExecutiveSummary, Keywords = d.Keywords, Tags = d.Tags,
                HasOriginal = d.HasOriginal, ViewsCount = d.ViewsCount, DownloadsCount = d.DownloadsCount
            })
            .ToListAsync(cancellationToken);
        return new(actor, documents, [], [], []);
    }

    /// <summary>
    /// PagesJson de los documentos indicados que el actor actual sigue pudiendo leer, por id.
    /// Los que ya no son legibles (o no existen) no aparecen en el resultado.
    /// </summary>
    public async Task<Dictionary<string, string>> LoadPagesAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct(StringComparer.Ordinal).ToList();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (idList.Count == 0) return result;
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var actor = await ActorAsync(db);
        foreach (var batch in idList.Chunk(100))
        {
            var rows = await Readable(db, actor).AsNoTracking()
                .Where(d => batch.Contains(d.Id))
                .Select(d => new { d.Id, d.PagesJson })
                .ToListAsync(cancellationToken);
            foreach (var row in rows) result[row.Id] = row.PagesJson;
        }
        return result;
    }

    private static async Task AttachPageVectorsAsync(AppDbContext db, List<DocumentItem> documents)
    {
        var embeddings = new List<PageEmbedding>();
        foreach (var batch in documents.Select(document => document.Id).Chunk(100))
            embeddings.AddRange(await db.PageEmbeddings.AsNoTracking()
                .Where(embedding => batch.Contains(embedding.DocumentId)).ToListAsync());
        // Un lookup por documento: antes se recorría la lista completa de vectores por cada documento.
        var byDocument = embeddings.ToLookup(embedding => embedding.DocumentId, StringComparer.Ordinal);
        foreach (var document in documents)
        {
            document.PageVectors = byDocument[document.Id]
                .GroupBy(embedding => embedding.PageNumber)
                .ToDictionary(group => group.Key, group => EmbeddingIndexer.FromBytes(group.Last().Vector));
        }
    }

    public async Task<List<AppUser>> ListProfilesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Users.AsNoTracking().Where(u => u.Status == "Activo").OrderBy(u => u.Name).ToListAsync();
    }

    /// <summary>
    /// Cambia el usuario de la sesión en memoria. La interfaz ya no lo usa (la identidad
    /// procede de la cookie autenticada); se conserva para la suite de comprobaciones.
    /// </summary>
    public async Task SwitchProfileAsync(string id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id && u.Status == "Activo")
            ?? throw new ValidationException("El perfil seleccionado no está activo.");
        Audit(db, user, "PROFILE_SWITCH", "Cambio de perfil solicitado por la suite de comprobaciones; no es un inicio de sesión.");
        await db.SaveChangesAsync();
        session.UserId = user.Id;
        session.LastDocumentCode = null;
    }

    public async Task<DocumentItem> ViewAsync(string id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var document = await db.Documents.SingleOrDefaultAsync(d => d.Id == id);
        await RequireAsync(db, actor, document is not null && Permissions.CanRead(actor, document), "VIEW");
        document!.ViewsCount++;
        Audit(db, actor, "VIEW", "Visualización del expediente.", document.InternalCode);
        await db.SaveChangesAsync();
        return document;
    }

    public async Task<byte[]> FileAsync(string id, bool download)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
        await RequireAsync(db, actor, document is not null && (download
            ? Permissions.CanDownload(actor, document) : Permissions.CanRead(actor, document)), "PDF");
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.DocumentId == id)
            ?? throw new InvalidOperationException("Este expediente de ejemplo no incluye PDF original.");
        await VerifyIntegrityAsync(db, actor, document!, file.Bytes);
        if (download)
        {
            await db.Documents.Where(d => d.Id == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.DownloadsCount, d => d.DownloadsCount + 1));
            Audit(db, actor, "DOWNLOAD", "Descarga del PDF original.", document!.InternalCode);
            await db.SaveChangesAsync();
        }
        return file.Bytes;
    }

    /// <summary>Comprueba que el PDF servido coincide con el SHA-256 registrado en la ingesta.</summary>
    private async Task VerifyIntegrityAsync(AppDbContext db, AppUser actor, DocumentItem document, byte[] bytes)
    {
        if (!document.HasOriginal || string.IsNullOrWhiteSpace(document.Sha256Hash)) return;
        var actual = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (string.Equals(actual, document.Sha256Hash, StringComparison.OrdinalIgnoreCase)) return;
        Audit(db, actor, "INTEGRITY_MISMATCH", $"El PDF de {document.InternalCode} no coincide con el SHA-256 registrado.", document.InternalCode, "ADVERTENCIA");
        await db.SaveChangesAsync();
        throw new InvalidDataException("La integridad del PDF no coincide con el SHA-256 registrado. La entrega se ha cancelado y el incidente se ha auditado.");
    }

    public async Task UploadAsync(DocumentItem metadata, byte[] bytes, IProgress<PipelineProgress>? progress = null)
    {
        progress?.Report(new(PipelineStage.Validating, "Validando permisos y archivo PDF"));
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAssign(actor, metadata.Department, metadata.Confidentiality), "UPLOAD");
        var document = new DocumentItem
        {
            Title = metadata.Title.Trim(), Author = metadata.Author.Trim(), Department = metadata.Department,
            Category = metadata.Category, Version = metadata.Version.Trim(), Confidentiality = metadata.Confidentiality,
            Tags = metadata.Tags
        };
        await Task.Run(() => processor.Process(document, bytes, progress));
        progress?.Report(new(PipelineStage.Persisting, "Guardando metadatos y PDF original en SQL Server"));
        await using var tx = await db.Database.BeginTransactionAsync();
        await DatabaseSetup.LockAsync(db);
        actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAssign(actor, document.Department, document.Confidentiality), "UPLOAD");
        var prefix = document.Category switch { "Contrato" => "CNT", "Política & Norma" => "POL", "Informe Financiero" => "FIN", "Reglamento" => "REG", "Dictamen" => "DIC", "Acta de Reunión" => "ACT", _ => "MAN" };
        document.InternalCode = $"{prefix}-{DateTime.UtcNow.Year}-{Catalog.NewId()[..12].ToUpperInvariant()}";
        ValidateDocument(document);
        await CheckQuotaAsync(db, document.Department, bytes.LongLength);
        db.Documents.Add(document);
        db.Files.Add(new DocumentFile { DocumentId = document.Id, Bytes = bytes });
        Audit(db, actor, "UPLOAD", $"{document.Title}. Estado: {document.OcrStatus}. SHA-256: {document.Sha256Hash}", document.InternalCode);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        progress?.Report(new(PipelineStage.Indexing, "Indexando páginas para búsqueda semántica local"));
        await TryIndexAsync(document.Id);
        await TrySyncPineconeAsync(document.Id);
        await TryIndexRagAsync(document.Id);
        progress?.Report(new(PipelineStage.Completed, "Documento cargado e indexado"));
    }

    private async Task TryIndexRagAsync(string documentId)
    {
        if (rag is null) return;
        try
        {
            await rag.IngestDocumentAsync(documentId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning("El expediente {DocumentId} se guardó, pero no se indexó por fragmentos ({Error}).",
                documentId, ex.GetType().Name);
        }
    }

    private async Task TrySyncPineconeAsync(string documentId)
    {
        if (pinecone is null || !pinecone.Enabled) return;
        try
        {
            await pinecone.SyncDocumentAsync(documentId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning("Pinecone no pudo sincronizar el expediente {DocumentId} ({Error}); el índice local sigue disponible.",
                documentId, ex.GetType().Name);
        }
    }

    private async Task TryIndexAsync(string documentId)
    {
        if (indexer is null) return;
        try
        {
            await indexer.IndexDocumentAsync(documentId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning("El expediente {DocumentId} se guardó, pero no se pudo indexar semánticamente ({Error}).",
                documentId, ex.GetType().Name);
        }
    }

    private static async Task CheckQuotaAsync(AppDbContext db, string department, long extraBytes, string? excluding = null)
    {
        var dept = await db.Departments.SingleOrDefaultAsync(d => d.Name == department)
            ?? throw new ValidationException("El departamento no existe.");
        var used = await db.Documents.Where(d => d.Department == department && d.HasOriginal && d.Id != excluding)
            .SumAsync(d => d.FileSizeBytes);
        if (used + extraBytes > dept.AllocatedStorageMB * 1024L * 1024)
            throw new ValidationException("La carga superaría la cuota del departamento.");
    }

    public async Task EditAsync(DocumentItem edited)
    {
        if (approvals is not null && approvals.Requires(SensitiveAction.DowngradeConfidentiality))
        {
            await using var db = await factory.CreateDbContextAsync();
            var actor = await ActorAsync(db);
            var current = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == edited.Id);
            if (current is not null && ApprovalRules.IsDowngrade(current.Confidentiality, edited.Confidentiality))
            {
                await RequireAsync(db, actor, Permissions.CanRead(actor, current) && Permissions.CanWrite(actor) &&
                    Permissions.CanAssign(actor, edited.Department, edited.Confidentiality), "UPDATE");
                ValidateDocument(edited);
                await GateAsync(SensitiveAction.DowngradeConfidentiality, nameof(DocumentItem), current.Id,
                    $"{current.InternalCode} {current.Title}",
                    new DocumentEditPayload(edited.Title, edited.Author, edited.Department, edited.Category, edited.Version,
                        edited.Confidentiality, edited.ExecutiveSummary, edited.Keywords, edited.Tags),
                    $"De «{current.Confidentiality}» a «{edited.Confidentiality}». La edición completa queda en espera.");
            }
        }
        await MutateDocumentAsync(edited.Id, "UPDATE", async (db, actor, document) =>
        {
            await RequireAsync(db, actor, Permissions.CanAssign(actor, edited.Department, edited.Confidentiality), "UPDATE");
            if (document.HasOriginal) await CheckQuotaAsync(db, edited.Department, document.FileSizeBytes, document.Id);
            document.Title = edited.Title.Trim();
            document.Author = edited.Author.Trim();
            document.Department = edited.Department;
            document.Category = edited.Category;
            document.Version = edited.Version.Trim();
            document.Confidentiality = edited.Confidentiality;
            document.ExecutiveSummary = edited.ExecutiveSummary.Trim();
            document.Keywords = edited.Keywords;
            document.Tags = edited.Tags;
            ValidateDocument(document);
        });
        await TryIndexAsync(edited.Id);
        await TrySyncPineconeAsync(edited.Id);
        await TryIndexRagAsync(edited.Id);
    }

    public async Task DeleteAsync(string id)
    {
        if (approvals is not null && approvals.Requires(SensitiveAction.DeleteDocument))
        {
            await using var db = await factory.CreateDbContextAsync();
            var actor = await ActorAsync(db);
            var current = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
            await RequireAsync(db, actor, current is not null && Permissions.CanRead(actor, current) && Permissions.CanAdmin(actor), "DELETE");
            await GateAsync(SensitiveAction.DeleteDocument, nameof(DocumentItem), id, $"{current!.InternalCode} {current.Title}",
                new { }, $"Eliminación definitiva del expediente, su PDF y sus índices ({current.PageCount} páginas).");
        }
        await MutateDocumentAsync(id, "DELETE", async (db, actor, document) =>
        {
            await RequireAsync(db, actor, Permissions.CanAdmin(actor), "DELETE");
            db.Documents.Remove(document);
        });
        // SQL ya borró páginas indexadas y fragmentos en cascada; faltan los vectores externos.
        await TryPurgeExternalVectorsAsync(id);
    }

    private async Task TryPurgeExternalVectorsAsync(string documentId)
    {
        try
        {
            if (rag is not null) await rag.RemoveDocumentAsync(documentId);
            if (pinecone is { Enabled: true }) await pinecone.DeleteDocumentAsync(documentId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning("El expediente {DocumentId} se borró, pero quedaron vectores externos ({Error}). " +
                "Ejecuta --rag-pinecone-sync.", documentId, ex.GetType().Name);
        }
    }

    public async Task ReprocessAsync(string id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var existing = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
        await RequireAsync(db, actor, existing is not null && Permissions.CanRead(actor, existing) && Permissions.CanWrite(actor), "REPROCESS");
        var file = await db.Files.AsNoTracking().SingleOrDefaultAsync(f => f.DocumentId == id)
            ?? throw new InvalidOperationException("No hay PDF original para reprocesar este expediente.");
        // El parseo PDF (trabajo de CPU) se ejecuta fuera de la transacción y del lock de mutaciones.
        var processed = new DocumentItem { Id = existing!.Id, InternalCode = existing.InternalCode, Title = existing.Title };
        await Task.Run(() => processor.Process(processed, file.Bytes));
        await MutateDocumentAsync(id, "REPROCESS", (_, _, document) =>
        {
            document.Pages = processed.Pages;
            document.PageCount = processed.PageCount;
            document.Sha256Hash = processed.Sha256Hash;
            document.FileSizeBytes = processed.FileSizeBytes;
            document.HasOriginal = processed.HasOriginal;
            document.OcrStatus = processed.OcrStatus;
            document.ExecutiveSummary = processed.ExecutiveSummary;
            document.Keywords = processed.Keywords;
            return Task.CompletedTask;
        });
        await TryIndexAsync(id);
        await TrySyncPineconeAsync(id);
        await TryIndexRagAsync(id);
    }

    /// <summary>Máximo de expedientes por reindexado desde la interfaz.</summary>
    public const int MaxReindexBatch = 100;

    /// <summary>
    /// Reconstruye los índices (páginas, Pinecone y fragmentos RAG) de los expedientes indicados.
    /// Solo administración general; no cambia el contenido de los expedientes y se registra en la bitácora.
    /// </summary>
    public async Task<(int Reindexed, int Failed)> ReindexAsync(IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0) return (0, 0);
        if (ids.Count > MaxReindexBatch)
            throw new ValidationException($"Se pueden reindexar hasta {MaxReindexBatch} expedientes por operación.");
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "REINDEX");
        var requested = ids.Distinct(StringComparer.Ordinal).ToList();
        var targets = await Readable(db, actor).AsNoTracking()
            .Where(document => requested.Contains(document.Id))
            .Select(document => new { document.Id, document.InternalCode })
            .ToListAsync();

        var failed = new List<string>();
        foreach (var target in targets)
        {
            try
            {
                if (indexer is { Enabled: true }) await indexer.IndexDocumentAsync(target.Id);
                if (pinecone is { Enabled: true }) await pinecone.SyncDocumentAsync(target.Id);
                if (rag is not null) await rag.IngestDocumentAsync(target.Id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not UnauthorizedAccessException)
            {
                failed.Add(target.InternalCode);
                logger?.LogWarning("No se pudo reindexar el expediente {DocumentId} ({Error}).", target.Id, ex.GetType().Name);
            }
        }

        var codes = string.Join(", ", targets.Select(target => target.InternalCode));
        Audit(db, actor, "REINDEX",
            TextAnalysis.Truncate($"Reindexado desde Calidad de {targets.Count} expediente(s): {codes}." +
                (failed.Count > 0 ? $" Fallos: {string.Join(", ", failed)}." : ""), 2000),
            status: failed.Count > 0 ? "ADVERTENCIA" : "EXITOSO");
        await db.SaveChangesAsync();
        return (targets.Count - failed.Count, failed.Count);
    }

    public async Task AddNoteAsync(string id, string text, int page)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4000) throw new ValidationException("La nota debe tener entre 1 y 4000 caracteres.");
        await MutateDocumentAsync(id, "NOTE", (_, actor, document) =>
        {
            if (page < 1 || page > document.PageCount) throw new ValidationException("Página de la nota inválida.");
            document.Notes = [..document.Notes, new(Catalog.NewId(), actor.Name, actor.Role, DateTimeOffset.UtcNow, text.Trim(), page)];
            return Task.CompletedTask;
        }, writeRequired: false);
    }

    private async Task MutateDocumentAsync(string id, string action, Func<AppDbContext, AppUser, DocumentItem, Task> mutation, bool writeRequired = true)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        var existing = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
        await RequireAsync(db, actor, existing is not null && Permissions.CanRead(actor, existing) &&
            (!writeRequired || Permissions.CanWrite(actor)), action);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await DatabaseSetup.LockAsync(db);
        actor = await ActorAsync(db);
        var document = await db.Documents.SingleAsync(d => d.Id == id);
        await RequireAsync(db, actor, Permissions.CanRead(actor, document) &&
            (!writeRequired || Permissions.CanWrite(actor)), action);
        await mutation(db, actor, document);
        Audit(db, actor, action, $"{action}: {document.Title}", document.InternalCode);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task SaveUserAsync(AppUser input, bool delete = false)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "ADMIN_USERS");
        Validate(input);
        if (!Catalog.Roles.Contains(input.Role) || input.Status is not ("Activo" or "Inactivo"))
            throw new ValidationException("Rol o estado inválido.");
        if (input.Id == actor.Id && (delete || input.Status != "Activo" || input.Role != "admin_general"))
            throw new ValidationException("No puedes eliminar, desactivar ni degradar tu propio perfil de administrador.");
        if (approvals is not null)
        {
            var previous = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == input.Id);
            if (delete && previous is not null && approvals.Requires(SensitiveAction.DeleteUser))
                await GateAsync(SensitiveAction.DeleteUser, nameof(AppUser), input.Id, $"{previous.Name} ({previous.Email})",
                    previous, "Eliminación de la cuenta.");
            if (!delete && previous is not null && previous.Role != input.Role && approvals.Requires(SensitiveAction.ChangeUserRole))
                await GateAsync(SensitiveAction.ChangeUserRole, nameof(AppUser), input.Id, $"{previous.Name} ({previous.Email})",
                    input, $"Rol: {Catalog.RoleLabel(previous.Role)} → {Catalog.RoleLabel(input.Role)}.");
        }
        await using var tx = await db.Database.BeginTransactionAsync();
        await DatabaseSetup.LockAsync(db);
        actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "ADMIN_USERS");
        if (!await db.Departments.AnyAsync(d => d.Name == input.Department)) throw new ValidationException("Departamento inválido.");
        var existing = await db.Users.SingleOrDefaultAsync(u => u.Id == input.Id);
        if (delete)
        {
            if (existing is null) throw new ValidationException("El usuario ya no existe.");
            db.Users.Remove(existing);
        }
        else
        {
            input.Email = input.Email.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Email == input.Email && u.Id != input.Id))
                throw new ValidationException("El correo ya está registrado.");
            if (existing is null) db.Users.Add(input);
            else db.Entry(existing).CurrentValues.SetValues(input);
        }
        Audit(db, actor, delete ? "DELETE_USER" : "UPDATE_USER", $"{input.Name} ({input.Email})");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task SaveDepartmentAsync(DepartmentInfo input)
    {
        Validate(input);
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "ADMIN_DEPARTMENTS");
        await using var tx = await db.Database.BeginTransactionAsync();
        await DatabaseSetup.LockAsync(db);
        actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "ADMIN_DEPARTMENTS");
        var existing = await db.Departments.SingleOrDefaultAsync(d => d.Id == input.Id);
        if (existing is not null && existing.Name != input.Name)
            throw new ValidationException("El nombre de un departamento existente no se puede cambiar.");
        if (await db.Departments.AnyAsync(d => d.Name == input.Name && d.Id != input.Id))
            throw new ValidationException("El departamento ya existe.");
        var used = await db.Documents.Where(d => d.Department == input.Name && d.HasOriginal).SumAsync(d => d.FileSizeBytes);
        if (used > input.AllocatedStorageMB * 1024L * 1024)
            throw new ValidationException("La cuota no puede ser menor que el almacenamiento ocupado.");
        if (existing is null) db.Departments.Add(input);
        else db.Entry(existing).CurrentValues.SetValues(input);
        Audit(db, actor, "UPDATE_DEPARTMENT", $"{input.Name}: {input.AllocatedStorageMB} MB");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task LogQueryAsync(string action, string query)
    {
        if (action is not ("SEARCH" or "AGENT_QUERY")) throw new ValidationException("Tipo de consulta inválido.");
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        Audit(db, actor, action, TextAnalysis.Truncate(query, 2000));
        await db.SaveChangesAsync();
    }

    public async Task LogRagQueryAsync(string details)
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        Audit(db, actor, "RAG_QUERY", details);
        await db.SaveChangesAsync();
    }

    public async Task<List<AuditEvent>> ExportAuditAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAudit(actor), "EXPORT_AUDIT");
        return await db.Audit.AsNoTracking().OrderByDescending(a => a.TimestampUTC).ToListAsync();
    }

    public async Task ResetAsync(string confirmation)
    {
        if (!DemoPolicy.AllowReset)
            throw new InvalidOperationException("El restablecimiento de datos de ejemplo está deshabilitado en este entorno.");
        if (!string.Equals(confirmation, "RESTABLECER", StringComparison.Ordinal))
            throw new ValidationException("Escribe RESTABLECER para confirmar el restablecimiento de los datos de ejemplo.");
        await using var db = await factory.CreateDbContextAsync();
        var actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "RESET");
        await GateAsync(SensitiveAction.Reset, "SYSTEM", "RESET", "datos de ejemplo", new { },
            "Borra expedientes, PDF, usuarios y departamentos actuales y restaura el seed. La bitácora se conserva.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await DatabaseSetup.LockAsync(db);
        actor = await ActorAsync(db);
        await RequireAsync(db, actor, Permissions.CanAdmin(actor), "RESET");
        await db.Files.ExecuteDeleteAsync();
        await db.Documents.ExecuteDeleteAsync();
        await db.Users.ExecuteDeleteAsync();
        await db.Departments.ExecuteDeleteAsync();
        var seed = DatabaseSetup.ReadSeed();
        db.Departments.AddRange(seed.Departments);
        db.Users.AddRange(seed.Users);
        db.Documents.AddRange(seed.Documents);
        Audit(db, actor, "RESET", "Datos de ejemplo restaurados por confirmación del administrador. La bitácora se conserva.");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        // La identidad no se reasigna aquí: procede de la cookie autenticada.
        session.LastDocumentCode = null;
    }
}

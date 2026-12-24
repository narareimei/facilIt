using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using FacilIt.Core.Models;
using FacilIt.Core.Ports;

namespace FacilIt.Infrastructure.Persistence;

/// <summary>
/// 思考データ（data）と表示状態（rendering）を分離した UTF-8 インデント付き JSON 永続化実装。
/// </summary>
public sealed class JsonProjectStorage : IProjectStorage
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DictionaryKeyPolicy = null,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> FileLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public async Task SaveAsync(string filePath, ProjectDocument document, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be null or whitespace.", nameof(filePath));
        }

        ArgumentNullException.ThrowIfNull(document);

        var fullPath = Path.GetFullPath(filePath);
        var fileLock = FileLocks.GetOrAdd(fullPath, _ => new SemaphoreSlim(1, 1));
        await fileLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = Path.Combine(
                directory ?? ".",
                $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

            try
            {
                var json = JsonSerializer.Serialize(document, SerializerOptions);
                await File.WriteAllTextAsync(tempPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), ct)
                    .ConfigureAwait(false);

                File.Move(tempPath, fullPath, overwrite: true);
            }
            catch
            {
                TryDeleteFile(tempPath);
                throw;
            }
        }
        finally
        {
            fileLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<ProjectLoadResult> LoadAsync(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be null or whitespace.", nameof(filePath));
        }

        var fullPath = Path.GetFullPath(filePath);
        var fileLock = FileLocks.GetOrAdd(fullPath, _ => new SemaphoreSlim(1, 1));
        string json;
        await fileLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            json = await File.ReadAllTextAsync(fullPath, Encoding.UTF8, ct).ConfigureAwait(false);
        }
        finally
        {
            fileLock.Release();
        }

        JsonDocument jsonDoc;
        try
        {
            jsonDoc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Project file contains invalid JSON.", ex);
        }

        using (jsonDoc)
        {
            var root = jsonDoc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Project file root must be a JSON object.");
            }

            var schemaVersion = ReadSchemaVersion(root);
            var thoughtData = ReadAndValidateData(root);
            var (renderingState, usedFallback) = ReadRenderingOrFallback(root);

            var document = new ProjectDocument
            {
                SchemaVersion = schemaVersion,
                Data = thoughtData,
                Rendering = renderingState
            };

            return new ProjectLoadResult(document, usedFallback);
        }
    }

    private static int ReadSchemaVersion(JsonElement root)
    {
        if (!TryGetPropertyCaseInsensitive(root, "schemaVersion", out var versionElement))
        {
            return 1;
        }

        if (versionElement.ValueKind != JsonValueKind.Number || !versionElement.TryGetInt32(out var version) || version <= 0)
        {
            throw new InvalidDataException("Invalid schemaVersion in project file.");
        }

        return version;
    }

    private static ThoughtData ReadAndValidateData(JsonElement root)
    {
        if (!TryGetPropertyCaseInsensitive(root, "data", out var dataElement) ||
            dataElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Project file is missing a valid 'data' section.");
        }

        if (!TryGetPropertyCaseInsensitive(dataElement, "trees", out var treesElement) ||
            treesElement.ValueKind != JsonValueKind.Array ||
            !TryGetPropertyCaseInsensitive(dataElement, "relations", out var relationsElement) ||
            relationsElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("Project 'data' section must contain 'trees' and 'relations' arrays.");
        }

        ThoughtData? data;
        try
        {
            data = dataElement.Deserialize<ThoughtData>(SerializerOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Project 'data' section could not be deserialized.", ex);
        }

        if (data is null || data.Trees is null || data.Relations is null)
        {
            throw new InvalidDataException("Project 'data' section is incomplete or null.");
        }

        ValidateThoughtDataIntegrity(data);
        return data;
    }

    private static void ValidateThoughtDataIntegrity(ThoughtData data)
    {
        var allNodeIds = new HashSet<string>(StringComparer.Ordinal);
        var treeIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var tree in data.Trees)
        {
            if (tree is null || string.IsNullOrWhiteSpace(tree.TreeId) || tree.Root is null)
            {
                throw new InvalidDataException("Project contains an invalid tree entry.");
            }

            if (!treeIds.Add(tree.TreeId))
            {
                throw new InvalidDataException($"Duplicate treeId '{tree.TreeId}' found in project.");
            }

            ValidateNodeSubtree(tree.Root, allNodeIds);
        }

        var relationIds = new HashSet<string>(StringComparer.Ordinal);
        var relationPairs = new HashSet<(string Source, string Target)>();
        foreach (var relation in data.Relations)
        {
            if (relation is null ||
                string.IsNullOrWhiteSpace(relation.RelationId) ||
                string.IsNullOrWhiteSpace(relation.SourceNodeId) ||
                string.IsNullOrWhiteSpace(relation.TargetNodeId))
            {
                throw new InvalidDataException("Project contains an invalid relation entry.");
            }

            if (!relationIds.Add(relation.RelationId))
            {
                throw new InvalidDataException($"Duplicate relationId '{relation.RelationId}' found in project.");
            }

            if (string.Equals(relation.SourceNodeId, relation.TargetNodeId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Project contains a self-referencing relation.");
            }

            if (!allNodeIds.Contains(relation.SourceNodeId) || !allNodeIds.Contains(relation.TargetNodeId))
            {
                throw new InvalidDataException("Project contains a relation referencing a non-existent node.");
            }

            if (!relationPairs.Add((relation.SourceNodeId, relation.TargetNodeId)))
            {
                throw new InvalidDataException("Project contains duplicate node relations.");
            }
        }
    }

    private static void ValidateNodeSubtree(ThoughtNode root, HashSet<string> allNodeIds)
    {
        var stack = new Stack<ThoughtNode>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var node = stack.Pop();
            if (string.IsNullOrWhiteSpace(node.NodeId))
            {
                throw new InvalidDataException("Project contains a node with an empty nodeId.");
            }

            if (string.IsNullOrWhiteSpace(node.Text))
            {
                throw new InvalidDataException($"Node '{node.NodeId}' has empty text.");
            }

            if (!allNodeIds.Add(node.NodeId))
            {
                throw new InvalidDataException($"Duplicate nodeId '{node.NodeId}' found in project.");
            }

            if (node.Children is null)
            {
                node.Children = new List<ThoughtNode>();
                continue;
            }

            foreach (var child in node.Children)
            {
                if (child is null)
                {
                    throw new InvalidDataException($"Node '{node.NodeId}' contains a null child.");
                }

                stack.Push(child);
            }
        }
    }

    private static (RenderingState Rendering, bool UsedFallback) ReadRenderingOrFallback(JsonElement root)
    {
        if (!TryGetPropertyCaseInsensitive(root, "rendering", out var renderingElement) ||
            renderingElement.ValueKind != JsonValueKind.Object)
        {
            return (new RenderingState(), true);
        }

        try
        {
            var rendering = renderingElement.Deserialize<RenderingState>(SerializerOptions);
            if (rendering is null)
            {
                return (new RenderingState(), true);
            }

            rendering.TreeExpandLevels ??= new Dictionary<string, int>();
            rendering.NodeStyles ??= new Dictionary<string, NodeRenderStyle>();

            foreach (var key in rendering.TreeExpandLevels.Keys.ToList())
            {
                if (rendering.TreeExpandLevels[key] < 0)
                {
                    rendering.TreeExpandLevels[key] = 0;
                }
            }

            if (rendering.GlobalMaxVisibleDepth is < 0)
            {
                rendering.GlobalMaxVisibleDepth = 0;
            }

            foreach (var nullKey in rendering.NodeStyles
                         .Where(kv => kv.Value is null)
                         .Select(kv => kv.Key)
                         .ToList())
            {
                rendering.NodeStyles.Remove(nullKey);
            }

            if (double.IsNaN(rendering.ZoomScale) || double.IsInfinity(rendering.ZoomScale) || rendering.ZoomScale <= 0)
            {
                rendering.ZoomScale = 1.0;
            }
            else
            {
                rendering.ZoomScale = Math.Clamp(rendering.ZoomScale, 0.25, 3.00);
            }

            if (double.IsNaN(rendering.GridSize) || double.IsInfinity(rendering.GridSize) || rendering.GridSize <= 0)
            {
                rendering.GridSize = 20.0;
            }

            return (rendering, false);
        }
        catch (JsonException)
        {
            return (new RenderingState(), true);
        }
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.TryGetProperty(propertyName, out value))
        {
            return true;
        }

        foreach (var prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // 一時ファイルのクリーンアップ失敗は無視
        }
    }
}

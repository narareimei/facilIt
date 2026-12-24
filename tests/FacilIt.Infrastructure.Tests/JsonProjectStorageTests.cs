using System.Text;
using FacilIt.Core.Models;
using FacilIt.Core.Ports;
using FacilIt.Infrastructure.Persistence;

namespace FacilIt.Infrastructure.Tests;

public class JsonProjectStorageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly IProjectStorage _sut = new JsonProjectStorage();

    public JsonProjectStorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "FacilIt.Infrastructure.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsyncAndLoadAsync_CompleteDocument_RoundTripsDataAndRendering()
    {
        var filePath = Path.Combine(_tempDir, "project.facilit.json");
        var doc = CreateSampleDocument();

        await _sut.SaveAsync(filePath, doc);
        var result = await _sut.LoadAsync(filePath);

        Assert.False(result.UsedRenderingFallback);
        var loaded = result.Document;

        Assert.Equal(doc.SchemaVersion, loaded.SchemaVersion);
        Assert.Equal(2, loaded.Data.Trees.Count);

        var loadedTree1 = loaded.Data.Trees[0];
        Assert.Equal("t-001", loadedTree1.TreeId);
        Assert.Equal("新規企画のアイデア", loadedTree1.Root.Text);
        Assert.Single(loadedTree1.Root.Children);
        Assert.Equal("ターゲットユーザー", loadedTree1.Root.Children[0].Text);

        Assert.Single(loaded.Data.Relations);
        Assert.Equal("r-001", loaded.Data.Relations[0].RelationId);
        Assert.Equal("n-002", loaded.Data.Relations[0].SourceNodeId);
        Assert.Equal("n-010", loaded.Data.Relations[0].TargetNodeId);

        Assert.Equal(1.25, loaded.Rendering.ZoomScale);
        Assert.Equal(20.0, loaded.Rendering.GridSize);
        Assert.True(loaded.Rendering.DefaultSnapToGrid);
        Assert.Equal(2, loaded.Rendering.GlobalMaxVisibleDepth);
        Assert.Equal(1, loaded.Rendering.TreeExpandLevels["t-001"]);

        var style1 = loaded.Rendering.NodeStyles["n-001"];
        Assert.Equal(100.0, style1.X);
        Assert.Equal(80.0, style1.Y);
        Assert.True(style1.IsGridSnapped);
        Assert.Equal("#111827", style1.ForegroundColorHex);
        Assert.Equal("#FEF08A", style1.BackgroundColorHex);

        var style2 = loaded.Rendering.NodeStyles["n-002"];
        Assert.Equal(265.0, style2.X);
        Assert.Equal(143.0, style2.Y);
        Assert.False(style2.IsGridSnapped);
        Assert.Null(style2.ForegroundColorHex);
        Assert.Null(style2.BackgroundColorHex);
    }

    [Fact]
    public async Task SaveAsync_WritesIndentedUtf8JsonWithSeparatedDataAndRenderingAndReadableJapanese()
    {
        var filePath = Path.Combine(_tempDir, "readable.facilit.json");
        var doc = CreateSampleDocument();

        await _sut.SaveAsync(filePath, doc);
        var json = await File.ReadAllTextAsync(filePath, Encoding.UTF8);

        Assert.Contains("\"data\"", json);
        Assert.Contains("\"rendering\"", json);
        Assert.Contains("新規企画のアイデア", json);
        Assert.Contains("ターゲットユーザー", json);
        Assert.Contains("\n", json);
        Assert.Contains("  ", json);
    }

    [Fact]
    public async Task SaveAsync_OverwriteExistingFile_UpdatesContent()
    {
        var filePath = Path.Combine(_tempDir, "overwrite.facilit.json");
        var initialDoc = CreateSampleDocument();
        await _sut.SaveAsync(filePath, initialDoc);

        initialDoc.Data.Trees[0].Root.Text = "更新後のアイデア";
        initialDoc.Rendering.ZoomScale = 2.0;

        await _sut.SaveAsync(filePath, initialDoc);
        var result = await _sut.LoadAsync(filePath);

        Assert.Equal("更新後のアイデア", result.Document.Data.Trees[0].Root.Text);
        Assert.Equal(2.0, result.Document.Rendering.ZoomScale);
    }

    [Fact]
    public async Task SaveAsync_CanceledDuringOverwrite_PreservesExistingFileContent()
    {
        var filePath = Path.Combine(_tempDir, "atomic.facilit.json");
        var initialDoc = CreateSampleDocument();
        await _sut.SaveAsync(filePath, initialDoc);
        var originalBytes = await File.ReadAllBytesAsync(filePath);

        var updatedDoc = CreateSampleDocument();
        updatedDoc.Data.Trees[0].Root.Text = "破壊されるべきではない変更";
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _sut.SaveAsync(filePath, updatedDoc, cts.Token));

        var afterBytes = await File.ReadAllBytesAsync(filePath);
        Assert.Equal(originalBytes, afterBytes);
    }

    [Fact]
    public async Task SaveAsync_InvalidPath_ThrowsException()
    {
        var invalidPath = Path.Combine(_tempDir, "nonexistent_dir_level1", "nested");
        Directory.CreateDirectory(invalidPath);
        var doc = CreateSampleDocument();

        // Passing an existing directory path as filePath should fail without corrupting anything
        await Assert.ThrowsAnyAsync<Exception>(() => _sut.SaveAsync(invalidPath, doc));
    }

    [Theory]
    [InlineData("{ invalid json")]
    [InlineData("{\"schemaVersion\": 1, \"rendering\": {}}")]
    [InlineData("{\"schemaVersion\": 1, \"data\": null, \"rendering\": {}}")]
    [InlineData("{\"schemaVersion\": 1, \"data\": \"corrupted\", \"rendering\": {}}")]
    public async Task LoadAsync_InvalidJsonOrCorruptedData_ThrowsInvalidDataException(string jsonContent)
    {
        var filePath = Path.Combine(_tempDir, $"corrupt_{Guid.NewGuid():N}.facilit.json");
        await File.WriteAllTextAsync(filePath, jsonContent, Encoding.UTF8);

        await Assert.ThrowsAsync<InvalidDataException>(() => _sut.LoadAsync(filePath));
    }

    [Theory]
    [InlineData(
        """
        {
          "schemaVersion": 1,
          "data": {
            "trees": [
              {
                "treeId": "t-001",
                "root": {
                  "nodeId": "n-001",
                  "text": "保護される思考",
                  "children": []
                }
              }
            ],
            "relations": []
          }
        }
        """)]
    [InlineData(
        """
        {
          "schemaVersion": 1,
          "data": {
            "trees": [
              {
                "treeId": "t-001",
                "root": {
                  "nodeId": "n-001",
                  "text": "保護される思考",
                  "children": []
                }
              }
            ],
            "relations": []
          },
          "rendering": null
        }
        """)]
    public async Task LoadAsync_MissingOrNullRendering_PreservesCoreDataAndUsesDefaultRenderingWithFallbackFlag(
        string jsonContent)
    {
        var filePath = Path.Combine(_tempDir, $"fallback_{Guid.NewGuid():N}.facilit.json");
        await File.WriteAllTextAsync(filePath, jsonContent, Encoding.UTF8);

        var result = await _sut.LoadAsync(filePath);

        Assert.True(result.UsedRenderingFallback);
        Assert.Single(result.Document.Data.Trees);
        Assert.Equal("保護される思考", result.Document.Data.Trees[0].Root.Text);

        Assert.NotNull(result.Document.Rendering);
        Assert.Equal(1.0, result.Document.Rendering.ZoomScale);
        Assert.Equal(20.0, result.Document.Rendering.GridSize);
        Assert.True(result.Document.Rendering.DefaultSnapToGrid);
        Assert.NotNull(result.Document.Rendering.NodeStyles);
        Assert.NotNull(result.Document.Rendering.TreeExpandLevels);
    }

    private static ProjectDocument CreateSampleDocument()
    {
        return new ProjectDocument
        {
            SchemaVersion = 1,
            Data = new ThoughtData
            {
                Trees =
                [
                    new ThoughtTree
                    {
                        TreeId = "t-001",
                        Root = new ThoughtNode
                        {
                            NodeId = "n-001",
                            Text = "新規企画のアイデア",
                            Children =
                            [
                                new ThoughtNode
                                {
                                    NodeId = "n-002",
                                    Text = "ターゲットユーザー",
                                    Children = []
                                }
                            ]
                        }
                    },
                    new ThoughtTree
                    {
                        TreeId = "t-002",
                        Root = new ThoughtNode
                        {
                            NodeId = "n-010",
                            Text = "競合分析",
                            Children = []
                        }
                    }
                ],
                Relations =
                [
                    new NodeRelation
                    {
                        RelationId = "r-001",
                        SourceNodeId = "n-002",
                        TargetNodeId = "n-010"
                    }
                ]
            },
            Rendering = new RenderingState
            {
                ZoomScale = 1.25,
                GridSize = 20.0,
                DefaultSnapToGrid = true,
                GlobalMaxVisibleDepth = 2,
                TreeExpandLevels = new Dictionary<string, int>
                {
                    ["t-001"] = 1,
                    ["t-002"] = 0
                },
                NodeStyles = new Dictionary<string, NodeRenderStyle>
                {
                    ["n-001"] = new NodeRenderStyle
                    {
                        X = 100.0,
                        Y = 80.0,
                        IsGridSnapped = true,
                        ForegroundColorHex = "#111827",
                        BackgroundColorHex = "#FEF08A"
                    },
                    ["n-002"] = new NodeRenderStyle
                    {
                        X = 265.0,
                        Y = 143.0,
                        IsGridSnapped = false,
                        ForegroundColorHex = null,
                        BackgroundColorHex = null
                    }
                }
            }
        };
    }
}

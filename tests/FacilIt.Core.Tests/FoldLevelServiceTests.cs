using FacilIt.Core.Models;
using FacilIt.Core.Services;

namespace FacilIt.Core.Tests;

public class FoldLevelServiceTests
{
    private readonly IFoldLevelService _sut = new FoldLevelService();

    [Theory]
    [InlineData(0, 120, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(2, 120, 2)] // Clamped at MaxDepth (2)
    [InlineData(2, -120, 1)]
    [InlineData(1, -1, 0)]
    [InlineData(0, -120, 0)] // Clamped at 0
    [InlineData(1, 0, 1)]
    public void AdjustTreeExpandLevel_VariousDeltas_AdjustsAndClampsWithinTreeDepth(
        int currentLevel,
        int scrollDelta,
        int expectedLevel)
    {
        var tree = CreateTreeWithDepthTwo("t-1");

        var nextLevel = _sut.AdjustTreeExpandLevel(tree, currentLevel, scrollDelta);

        Assert.Equal(expectedLevel, nextLevel);
    }

    [Fact]
    public void AdjustTreeExpandLevel_RootOnlyTree_ClampsToZero()
    {
        var tree = new ThoughtTree
        {
            TreeId = "t-root-only",
            Root = new ThoughtNode { NodeId = "n-1", Text = "Root" }
        };

        Assert.Equal(0, _sut.AdjustTreeExpandLevel(tree, 0, 120));
        Assert.Equal(0, _sut.AdjustTreeExpandLevel(tree, 0, -120));
    }

    [Fact]
    public void AdjustGlobalExpandLevel_MultipleTrees_AdjustsEachByOneAndClampsToIndividualMaxDepth()
    {
        var deepTree = CreateTreeWithDepthTwo("t-deep");
        var shallowTree = new ThoughtTree
        {
            TreeId = "t-shallow",
            Root = new ThoughtNode { NodeId = "n-s1", Text = "RootOnly" }
        };

        var doc = new ProjectDocument
        {
            Data = new ThoughtData
            {
                Trees = [deepTree, shallowTree]
            },
            Rendering = new RenderingState
            {
                TreeExpandLevels = new Dictionary<string, int>
                {
                    ["t-deep"] = 1,
                    ["t-shallow"] = 0
                }
            }
        };

        var expanded = _sut.AdjustGlobalExpandLevel(doc, scrollDelta: 120);
        Assert.Equal(2, expanded["t-deep"]);
        Assert.Equal(0, expanded["t-shallow"]); // Clamped at shallowTree's MaxDepth (0)

        doc.Rendering.TreeExpandLevels["t-deep"] = 2;
        doc.Rendering.TreeExpandLevels["t-shallow"] = 0;

        var collapsed = _sut.AdjustGlobalExpandLevel(doc, scrollDelta: -120);
        Assert.Equal(1, collapsed["t-deep"]);
        Assert.Equal(0, collapsed["t-shallow"]); // Clamped at 0
    }

    private static ThoughtTree CreateTreeWithDepthTwo(string treeId)
    {
        return new ThoughtTree
        {
            TreeId = treeId,
            Root = new ThoughtNode
            {
                NodeId = $"{treeId}-0",
                Text = "Root",
                Children =
                [
                    new ThoughtNode
                    {
                        NodeId = $"{treeId}-1",
                        Text = "Child",
                        Children =
                        [
                            new ThoughtNode
                            {
                                NodeId = $"{treeId}-2",
                                Text = "GrandChild"
                            }
                        ]
                    }
                ]
            }
        };
    }
}

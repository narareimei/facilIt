using FacilIt.Core.Models;

namespace FacilIt.Core.Ports;

/// <summary>
/// [重要領域] 分離データ構造（data / rendering）の永続化ポート契約。
/// </summary>
public interface IProjectStorage
{
    Task SaveAsync(string filePath, ProjectDocument document, CancellationToken ct = default);
    Task<ProjectLoadResult> LoadAsync(string filePath, CancellationToken ct = default);
}

/// <summary>
/// プロジェクト読込結果。レンダリング情報欠損時のフォールバック発生有無を含む。
/// </summary>
public sealed record ProjectLoadResult(
    ProjectDocument Document,
    bool UsedRenderingFallback);

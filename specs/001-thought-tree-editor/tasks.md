# Tasks: 思考促進ツリーエディタ（Thought Tree Editor）

**Input**: [Design documents](./) (`spec.md`, `plan.md`, `research.md`, `data-model.md`, `contracts/`, `quickstart.md`)

**Constitution Gates Applied**: [constitution.md](../../.specify/memory/constitution.md) v1.1.0（コンテキスト分離テスト、領域別検証モード、残リスク完了ゲート、シンプルさ・移植可能な階層構造）

## 領域分類（重要領域 vs 通常領域）

| 領域区分 | 対象コンポーネント | 検証モード | 実装時のテスト参照 | 補助策 |
| :--- | :--- | :--- | :--- | :--- |
| **重要領域** | `TreeService` (US1), `JsonProjectStorage` (US3) | **事後検証型** | **非公開（参照禁止）** | 揺さぶり質問・ミューテーションテスト・独立AIレビュー |
| **通常領域** | `GridSnapService` [リファレンス実装], `FoldLevelService`, `ZoomService`, `ColorValidationService` (US2) | **TDD型** | **参照可**（書き換え・ハードコーディング禁止） | 通常単体テスト |

## Format: `[ID] [P?] [Story?] Description`

- **[P]**: 異なるファイルで依存関係がなく並列実行可能
- **[Story]**: 対応するユーザーストーリー（`[US1]`, `[US2]`, `[US3]`）
- **テスト運用**: すべてのテスト設計・作成タスクは実装コードを見せない別セッションで実施し、**実装時のテスト参照可否は領域別に運用する（重要領域＝非公開・事後検証型／通常領域＝参照可・TDD型）**。
- **物理分離とセッション分離（案A＋実装別セッション）**:
  1. **テスト作成セッション**: 隔離ブランチ（`test/001-critical-hidden`）等でテストを作成する（重要領域テストはメイン作業ツリーに配置しない）。
  2. **実装セッション（別セッション）**: テスト作成とは独立した別セッションで実装を行う。重要領域テストは作業ツリーに未配置のため物理的に参照不可、通常領域のみTDD用テストを参照可（書き換え禁止）とする。
  3. **事後検証ゲート（親セッション）**: 実装完了後、隔離ブランチから重要領域テストを取り込んで（`git checkout test/001-critical-hidden -- ...`）T014・T029 の事後検証を実行する。

---

## Phase 1: Setup（ソリューション・プロジェクト初期構成）

**Purpose**: 移植可能な3層構造（Core / Infrastructure / App）とテストプロジェクトの骨格を作成する。

- [X] T001 Create solution `FacilIt.sln` and directory layout (`src/`, `tests/`) at repository root `FacilIt.sln`
- [X] T002 [P] Create platform-independent core library project `src/FacilIt.Core/FacilIt.Core.csproj` (`net9.0`, zero external/UI dependencies)
- [X] T003 [P] Create infrastructure project `src/FacilIt.Infrastructure/FacilIt.Infrastructure.csproj` (`net9.0`, referencing `FacilIt.Core`)
- [X] T004 [P] Create WPF application project `src/FacilIt.App/FacilIt.App.csproj` (`net9.0-windows`, referencing `FacilIt.Core` and `FacilIt.Infrastructure`)
- [X] T005 [P] Create xUnit test projects `tests/FacilIt.Core.Tests/FacilIt.Core.Tests.csproj` and `tests/FacilIt.Infrastructure.Tests/FacilIt.Infrastructure.Tests.csproj`

---

## Phase 2: Foundational（モデル・ポート・インターフェース契約の先行配置）

**Purpose**: テスト設計セッションが実装を見ずにコンパイル可能なテストを書けるよう、モデルと公開インターフェース署名のみを配置する（実装本体はまだ書かない）。

**⚠️ CRITICAL**: すべてのユーザーストーリー作業・別セッションテスト作成はこのフェーズ完了後に開始する。

- [X] T006 [P] Create core data models (`ProjectDocument`, `ThoughtData`, `ThoughtTree`, `ThoughtNode`, `NodeRelation`) with exact fields from `data-model.md` in `src/FacilIt.Core/Models/ThoughtModels.cs`
- [X] T007 [P] Create rendering models (`RenderingState`, `NodeRenderStyle`) with default values from `data-model.md` in `src/FacilIt.Core/Models/RenderingModels.cs`
- [X] T008 [P] Define `ITreeService`, `IGridSnapService`, `IFoldLevelService`, `IZoomService`, `IColorValidationService` signatures per `contracts/core-domain-api.md` in `src/FacilIt.Core/Services/IServices.cs`
- [X] T009 [P] Define `IProjectStorage` and `ProjectLoadResult` per `contracts/core-domain-api.md` in `src/FacilIt.Core/Ports/IProjectStorage.cs`

**Checkpoint**: 契約・型定義が完了し、`dotnet build FacilIt.sln` が通る状態。

---

## Phase 3: User Story 1 - 言葉の素早い入力と複数ツリーの階層構造化 (Priority: P1) 🎯 MVP

**Goal**: 1画面に複数ツリーを作成・階層編集でき、ツリー／葉同士を関連付けられるコア機能と最小UIを提供する。

**Independent Test**: 新規プロジェクト上で複数ツリー作成・子ノード連続追加・ノード削除・クロスツリー関連付けが整合性を保って動作し、関連先削除時のダングリングリンクが発生しないこと。

### テスト設計・作成（別セッション／実装非参照） ⚠️

- [X] T010 [US1] [重要領域] In an isolated session (no implementation access), design and write unit tests for `ITreeService` (`ThoughtNode.Text` non-blank, unique `NodeId`, cycle prevention, `NodeRelation.SourceNodeId != TargetNodeId`, duplicate relation rejection, cascade delete per `data-model.md` and `contracts/core-domain-api.md`) in `tests/FacilIt.Core.Tests/TreeServiceTests.cs`

### 実装（重要領域：テスト非公開で契約のみから実装）

- [X] T011 [US1] [重要領域] Implement `TreeService` WITHOUT viewing `TreeServiceTests.cs`, enforcing `ThoughtNode.Text`, `ThoughtTree.TreeId`, `ThoughtNode.NodeId`, `NodeRelation.SourceNodeId`, and `NodeRelation.TargetNodeId` constraints from `data-model.md` in `src/FacilIt.Core/Services/TreeService.cs`
- [X] T012 [US1] Implement `MainViewModel` and `NodeViewModel` supporting fast keyboard node creation/editing, multi-tree management, and cross-tree relation creation in `src/FacilIt.App/ViewModels/MainViewModel.cs`
- [X] T013 [US1] Implement WPF canvas and fast input interaction (`Enter`/`Tab` continuous input, relation drawing) in `src/FacilIt.App/Views/MainWindow.xaml` and `src/FacilIt.App/Views/MainWindow.xaml.cs`

### テスト実行・検証ゲート & 検出力確認（重要領域）

- [X] T014 [US1] [重要領域-事後検証ゲート] Run `dotnet test tests/FacilIt.Core.Tests/FacilIt.Core.Tests.csproj --filter TreeServiceTests`; if any test fails, classify whether it is an implementation bug or `spec.md` ambiguity before fixing
- [X] T015 [US1] [重要領域-検出力確認] Perform QA guide auxiliary checks on `TreeService`: (a) challenge assumptions/boundary rationale, (b) temporary mutation test to verify `TreeServiceTests` catches injected defects, (c) independent AI review of `src/FacilIt.Core/Services/TreeService.cs`
  - **完了条件**: (a) 循環・削除・関連の境界質問を3点以上実施し判定済み、(b) 一時的変異を3件以上注入してテスト検知を確認（未検知はテスト補強または理由明記・復元済み）、(c) 独立レビュー指摘を「修正／見送り理由」付きで処理済み。

**Checkpoint**: US1（MVP）が独立して動作・検証完了。

---

## Phase 4: User Story 2 - 視認性と一覧性を高める配置・展開制御・拡大縮小・着色 (Priority: P2)

**Goal**: グリッド吸着／微調整配置、マウススクロールによる全体・個別ツリーの展開レベル変更、全体拡大縮小、および文字前景色・背景色の着色を提供する。

**Independent Test**: グリッド吸着と微調整、全体/個別ツリーのスクロール展開、拡大縮小（25%〜300%）、文字前景色・背景色設定とフォールバックが独立して検証できる。

### テスト設計・作成（別セッション／実装非参照） ⚠️

- [X] T016 [P] [US2] [通常領域-リファレンス] In an isolated session, write unit tests for `IGridSnapService` (`RenderingState.GridSize > 0`, `NodeRenderStyle.IsGridSnapped` per `data-model.md`) in `tests/FacilIt.Core.Tests/GridSnapServiceTests.cs` (verify Red state)
- [X] T017 [P] [US2] [通常領域] In an isolated session, write unit tests for `IFoldLevelService` (`RenderingState.TreeExpandLevels`, clamp `[0, MaxDepth]` per `data-model.md`) in `tests/FacilIt.Core.Tests/FoldLevelServiceTests.cs` (verify Red state)
- [X] T018 [P] [US2] [通常領域] In an isolated session, write unit tests for `IZoomService` (`RenderingState.ZoomScale` clamp `[0.25, 3.00]` per `data-model.md`) in `tests/FacilIt.Core.Tests/ZoomServiceTests.cs` (verify Red state)
- [X] T019 [P] [US2] [通常領域] In an isolated session, write unit tests for `IColorValidationService` (`NodeRenderStyle.ForegroundColorHex`, `NodeRenderStyle.BackgroundColorHex` per `data-model.md`) in `tests/FacilIt.Core.Tests/ColorValidationServiceTests.cs` (verify Red state)

### 実装（通常領域：TDD型・テスト参照可／書き換え禁止）

- [X] T020 [US2] [通常領域-リファレンス実装] Implement `GridSnapService` via TDD (no test edits, no hardcoding) in `src/FacilIt.Core/Services/GridSnapService.cs` and establish as minimal reference implementation
- [X] T021 [P] [US2] Implement `FoldLevelService` via TDD following the `GridSnapService` reference style in `src/FacilIt.Core/Services/FoldLevelService.cs`
- [X] T022 [P] [US2] Implement `ZoomService` via TDD following the `GridSnapService` reference style in `src/FacilIt.Core/Services/ZoomService.cs`
- [X] T023 [P] [US2] Implement `ColorValidationService` via TDD following the `GridSnapService` reference style in `src/FacilIt.Core/Services/ColorValidationService.cs`
- [X] T024 [US2] Integrate grid snap/fine-adjust drag, mouse-wheel fold/expand (global and per-tree), overall zoom (`ScaleTransform`), and node foreground/background color picker into `src/FacilIt.App/ViewModels/MainViewModel.cs` and `src/FacilIt.App/Views/MainWindow.xaml`

### テスト実行・検証ゲート（通常領域）

- [X] T025 [US2] Run `dotnet test tests/FacilIt.Core.Tests/FacilIt.Core.Tests.csproj` and confirm all US2 unit tests pass without any modification to test code

**Checkpoint**: US1・US2 が独立して動作・検証完了。

---

## Phase 5: User Story 3 - データと表示状態を分離した保存・読込 (Priority: P3)

**Goal**: 「データ・構造・関係」と「レンダリング属性・表示状態」を分離したテキストエディタ確認可能な JSON 形式で、新規保存・上書き保存・読込を実現する。

**Independent Test**: 保存ファイルがテキストエディタで階層構造・関連・表示状態を確認でき、再読込時にデータと表示状態（拡大率・展開レベル・座標・色）が100%復元されること。また `rendering` 欠損ファイルでも `data` を保護して開けること。

### テスト設計・作成（別セッション／実装非参照） ⚠️

- [X] T026 [US3] [重要領域] In an isolated session (no implementation access), design and write tests for `IProjectStorage` (round-trip `data`/`rendering` separation, human-readable indented UTF-8 JSON per `contracts/project-file-schema.md`, atomic overwrite safety, corrupt `data` error, `rendering`-missing fallback) in `tests/FacilIt.Infrastructure.Tests/JsonProjectStorageTests.cs`

### 実装（重要領域：テスト非公開で契約のみから実装）

- [X] T027 [US3] [重要領域] Implement `JsonProjectStorage` WITHOUT viewing `JsonProjectStorageTests.cs`, enforcing `ProjectDocument.SchemaVersion`, `ProjectDocument.Data`, `ProjectDocument.Rendering` separation and atomic file replacement per `data-model.md` and `contracts/project-file-schema.md` in `src/FacilIt.Infrastructure/Persistence/JsonProjectStorage.cs`
- [X] T028 [US3] Wire New Save (`SaveAs`), Overwrite Save (`Save`), and Open (`Load`) commands with dirty-state tracking in `src/FacilIt.App/ViewModels/MainViewModel.cs` and `src/FacilIt.App/Views/MainWindow.xaml`

### テスト実行・検証ゲート & 検出力確認（重要領域）

- [X] T029 [US3] [重要領域-事後検証ゲート] Run `dotnet test tests/FacilIt.Infrastructure.Tests/FacilIt.Infrastructure.Tests.csproj`; if any test fails, classify whether it is an implementation bug or `spec.md` ambiguity before fixing
- [X] T030 [US3] [重要領域-検出力確認] Perform QA guide auxiliary checks on `JsonProjectStorage`: (a) challenge edge cases (partial write, corrupt JSON, missing `rendering`), (b) temporary mutation test on `JsonProjectStorage` to verify test detection power, (c) independent AI review of `src/FacilIt.Infrastructure/Persistence/JsonProjectStorage.cs`
  - **完了条件**: (a) 部分書込・破損JSON・rendering欠損の前提を検証済み、(b) シリアライズ/復元/原子置換の変異を3件以上注入してテスト検知を確認（復元済み）、(c) 独立レビューの重大指摘を解消し、残件はT033の残リスク欄へ転記済み。

**Checkpoint**: すべてのユーザーストーリー（US1〜US3）が独立して機能・検証完了。

---

## Phase 6: Polish & 完了ゲート（残リスクの明示）

**Purpose**: アーキテクチャ純度確認、E2E 検証、および憲章 原則IV に基づく最終完了ゲートの記録。

- [X] T031 [P] Verify `src/FacilIt.Core/FacilIt.Core.csproj` has zero references to WPF/UI or `FacilIt.Infrastructure` (portable layered architecture check per Constitution Principle VII)
- [X] T032 Run full solution build and test suite (`dotnet build FacilIt.sln && dotnet test FacilIt.sln`) and execute End-to-End scenarios in `specs/001-thought-tree-editor/quickstart.md`
- [X] T033 **[完了ゲート]** Record verified scope, process compliance (context-isolated tests, TDD vs hidden post-verification, auxiliary checks on critical domains), and remaining unverified risks (including detection/rollback measures) in the Completion Gate section below before declaring feature complete

### 完了ゲート記録欄（T033 実施時に記入）

- **プロセス遵守状況**:
  - **コンテキスト分離（案A）**: テスト設計セッション（`test/001-critical-hidden`）と実装セッション（`001-thought-tree-editor`）を完全分離し、重要領域テスト（`TreeServiceTests.cs`, `JsonProjectStorageTests.cs`）は実装完了後の事後検証ゲート（T014, T029）まで作業ツリーへ未配置（物理的非公開）で運用した。
  - **領域別検証モード**: 通常領域（`GridSnapService`, `FoldLevelService`, `ZoomService`, `ColorValidationService`）は TDD型で全43件パス（テスト改変なし）。重要領域（`TreeService`, `JsonProjectStorage`）は非公開事後検証で初回から全32件パス（合計75件合格・0失敗）。
  - **補助策（T015, T030）**: 各3件の一時的変異注入ですべてテスト検知を確認・復元済み。独立AIレビュー指摘のうち `JsonProjectStorage` の `trees`/`relations` 配列必須検証、`RelationId` 一意・非空検証、並列アクセス用パス単位 `SemaphoreSlim` 排他、`nodeStyles` null除去・展開レベル下限クランプ、および `TreeService` の循環検出防御・初期Y座標グリッド整合・座標有限値検証を修正反映し、全75件テスト再パスを確認済み。
- **検証済み範囲（Verified Scope）**:
  - `FacilIt.Core`（`TreeService`, `GridSnapService`, `FoldLevelService`, `ZoomService`, `ColorValidationService`）の全64件の単体テスト合格。WPF/UI/外部依存ゼロを確認（`FacilIt.Core.csproj`）。
  - `FacilIt.Infrastructure`（`JsonProjectStorage`）の全11件の単体テスト合格（`data`/`rendering`分離JSONラウンドトリップ、日本語テキスト可読性、原子的置換、破損時例外、rendering欠損時フォールバック）。
  - `FacilIt.sln` 全5プロジェクト（WPF UI 層 `FacilIt.App` 含む）のビルド成功（0警告・0エラー）。
- **未検証の残リスク（Residual Risks & Mitigation）**:
  - **WPF UI の実画面対話操作（E2E手動確認）**: `FacilIt.App` はビルド成功済みだが、Windows 11 実画面でのキーボード連続入力の体感速度、ドラッグ微調整、マウスホイール展開、拡大縮小、着色ピッカー、`SaveFileDialog`/`OpenFileDialog` の実機 E2E 操作は未実施（`dotnet run --project src/FacilIt.App/FacilIt.App.csproj` で起動し `quickstart.md` の E2E シナリオを人間が最終確認することで解消可能）。
  - **将来バージョン互換性（`schemaVersion > 1`）**: `JsonProjectStorage` は現在 `schemaVersion <= 0` のみ拒否しており、未知の将来バージョン（`> 1`）は v1 互換として読み込む設計（将来バージョン追加時にバージョン判定を追加予定）。
  - **切り戻し・保全策**: コアデータとレンダリングは分離されており、保存時は一時ファイル経由の原子的置換を行うため既存ファイル破損リスクは極めて低い。

---

## Dependencies & Execution Order

- **Phase 1 (Setup)** → **Phase 2 (Foundational)**: 必須（契約・型定義確定後に各ストーリーの別セッションテスト作成へ進む）
- **Phase 3 (US1)** → **Phase 4 (US2)** → **Phase 5 (US3)**: 優先度順（P1 MVP → P2 → P3）。ただし Phase 2 完了後、Core サービスのテスト作成タスク（T010, T016〜T019, T026）は別セッションで並列実施可能。
- **Phase 6 (Polish & Gate)**: 全ストーリー完了後に実施し、T033 の完了ゲート記録をもって完了とする。

## Implementation Strategy

1. **MVP First**: Phase 1 → Phase 2 → Phase 3 (US1) を最優先で完成させ、思考の素早い入力・複数ツリー・関連付けの成立を確認する。
2. **Reference-Driven Standard Domain**: Phase 4 では最初に `GridSnapService` をリファレンス実装（T020）として整え、残りの通常領域サービスを並列で TDD 実装する。
3. **Strict Isolation for Critical Domains**: `TreeService`（T010→T011→T014→T015）と `JsonProjectStorage`（T026→T027→T029→T030）は、実装セッションにテストコードを見せずに事後検証ゲートを通す。

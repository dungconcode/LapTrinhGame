# UNDERLAB — Tài liệu dự án

| File | Cho ai | Nội dung |
|---|---|---|
| [10_HANDOFF.md](10_HANDOFF.md) | **người code tiếp — ĐỌC ĐẦU TIÊN** | Trạng thái hiện tại, kế hoạch sắp tới theo ưu tiên, menu/tool/test, lưu ý dễ vấp |
| [12_AI_PROJECT_GUIDE.md](12_AI_PROJECT_GUIDE.md) | AI coding agent và dev mới | Thứ tự đọc theo task, luồng runtime, cách truy reference Unity và chọn bài kiểm tra |
| [11_GEMINI_OXY_DAT_CUNG.md](11_GEMINI_OXY_DAT_CUNG.md) | người gen ảnh | Prompt Gemini: oxy, đất cứng, vết nứt, cách vỡ, khí độc |
| [01_ROADMAP.md](01_ROADMAP.md) | 2 dev | 4 tuần, milestone, task ID chia Dev A / Dev B, phụ thuộc, scope |
| [02_ASSET_PIPELINE.md](02_ASSET_PIPELINE.md) | 2 dev | Hệ thống asset 3 tầng (placeholder → AI → final), manifest, cách code dùng, cách thay art |
| [03_ART_TEAM_GUIDE.md](03_ART_TEAM_GUIDE.md) | **nhóm art** | Thông số vẽ, đặt tên, cấu trúc Drive, lịch art mới, checklist |
| [04_AI_PROMPTS.md](04_AI_PROMPTS.md) | 2 dev | Chia việc ChatGPT/Gemini/Claude, style block, prompt từng loại asset |
| [05_GIT_WORKFLOW.md](05_GIT_WORKFLOW.md) | 2 dev | Nhánh, ownership folder, tránh conflict scene, Smart Merge |
| [07_BALANCE.md](07_BALANCE.md) | dev | Số cân bằng hiện tại, lý do, cách chỉnh lại sau playtest (`Tools/balance_model.py`) |
| [09_EXPANSION_PLAN.md](09_EXPANSION_PLAN.md) | dev | Kế hoạch mở rộng: phòng thí nghiệm hoá học (thao tác tay), quái 4 phía, đạn nâng cấp |
| [08_AI_ASSET_REVIEW.md](08_AI_ASSET_REVIEW.md) | người gen asset + dev | Kết quả duyệt ảnh AI, danh sách cần gen lại |
| [06_ASSET_LIST_CHATGPT.md](06_ASSET_LIST_CHATGPT.md) | **người gen asset** | 76 asset cần gen bằng ChatGPT, prompt dán sẵn, thứ tự ưu tiên, cách nộp lên Drive. Sinh lại: `python Tools/make_asset_list.py` |
| [../AGENTS.md](../AGENTS.md) / [../CLAUDE.md](../CLAUDE.md) | Codex / Claude Code | Quy ước code để AI agent tuân theo |
| [../Assets/_Game/Art/asset_manifest.csv](../Assets/_Game/Art/asset_manifest.csv) | tất cả | Danh sách ~110 asset + trạng thái (import vào Google Sheets để share nhóm art) |
| [../Tools/ai_sheet.py](../Tools/ai_sheet.py) | 2 dev | Ảnh AI → PNG chuẩn (xoá nền, cắt grid, căn pivot) |

## Vào dự án đang phát triển

1. Đọc [handoff](10_HANDOFF.md), [luật sửa repo](../AGENTS.md) và [bản đồ đọc theo task](12_AI_PROJECT_GUIDE.md#đọc-theo-task).
2. Mở Unity 6000.0.44f1, chọn `Assets/_Game/Scenes/Main_Menu.unity`, bấm Play rồi chọn **BẮT ĐẦU** hoặc **CHƠI TIẾP**. Gameplay nằm trong `Main_Scene.unity`. Dùng sandbox tương ứng khi cần cô lập Mining hoặc Defense.
3. Tra [roadmap](01_ROADMAP.md) khi cần task ID và [workflow Git](05_GIT_WORKFLOW.md) khi cần xác định ownership.

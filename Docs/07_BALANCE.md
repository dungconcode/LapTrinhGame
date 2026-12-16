# Cân bằng game (R03)

Boss 1 dùng hình cận chiến phóng 2,5 lần. Máu gốc 4700, tốc độ 0,55 ô/giây, sát thương 14 mỗi 3 giây. Wave 10 nhân máu 0,72 × 1,1⁹, tương đương 7979 HP. Boss chỉ đi bộ và đánh vòm.

## Vấn đề của số cũ
- Cả **10 wave giống hệt nhau** (5 quái cận chiến), **không có boss**, không khó dần.
- Mỗi wave tổng máu quái 200 ⇒ bắn ~3 giây là xong, base không mất máu.
- Sắt dư: đến wave 5 đã mua gần hết nâng cấp, cuối game dư ~190 sắt ⇒ không phải lựa chọn gì.

## Mục tiêu
| Tiêu chí | Mục tiêu |
|---|---|
| Thời gian 1 run | 15–20 phút |
| Độ khó | Wave 1–5 an toàn để học; từ wave 6 base bắt đầu mất máu; wave 9 mất ~⅓; **boss wave khó nhưng thắng được** |
| Kinh tế | Không mua hết được ⇒ phải chọn (đào nhanh hơn hay pháo mạnh hơn) |
| Quặng hiếm | S từ độ sâu 10, Mg từ 30, KCl từ 50 ⇒ đạn đặc biệt là phần thưởng cho việc đào sâu |

## Số mới

**Thời gian đào mỗi wave (giây):** 60 · 65 · 70 · 70 · 75 · 75 · 80 · 80 · 85 · 90

**Wave** (cận chiến / bay / bắn xa / boss · hệ số máu · hệ số tốc độ · giây giữa 2 con):

| Wave | Quái | Máu × | Tốc độ × | Spawn (s) |
|---|---|---|---|---|
| 1 | 4 / 0 / 0 | 1.00 | 1.00 | 1.8 |
| 2 | 6 / 0 / 0 | 1.10 | 1.04 | 1.7 |
| 3 | 6 / 2 / 0 | 1.21 | 1.09 | 1.5 |
| 4 | 7 / 3 / 1 | 1.33 | 1.14 | 1.83 |
| 5 | 8 / 3 / 2 | 1.46 | 1.19 | 1.73 |
| 6 | 9 / 4 / 3 | 1.61 | 1.25 | 1.68 |
| 7 | 10 / 5 / 3 | 1.77 | 1.30 | 1.58 |
| 8 | 12 / 6 / 4 | 1.95 | 1.36 | 1.48 |
| 9 | 14 / 7 / 5 | 2.14 | 1.42 | 1.38 |
| 10 | 6 / 4 / 3 + **BOSS** | 1.70 | 1.34 | 1.3 |

**Giá nâng cấp (sắt):**

| Nâng cấp | Cũ | Mới |
|---|---|---|
| Khoan | 5·10·20·35 | **8·16·30·50** |
| Tốc độ | 5·10·20·35 | **6·12·22·36** |
| Sức mang | 5·10·20·35 | **8·16·30·50** |
| Jetpack | 5·10·20·35 | **6·12·22·36** |
| Thang máy | 20 | **30** |
| Sát thương pháo | 5·10·20·35·50 | **8·16·28·45·65** |
| Xoay pháo | 5·10·20·35·50 | **6·12·22·35·50** |
| Máu base | 5·10·20·35·50 | **10·20·35·55·80** |
| Bom (mỗi quả) | 5 | **6** |
| Sửa base (+100) | 5 | **8** |

## Đo trong Unity Play Mode ngày 16/12/2026

Trong `Demo_Scene`, chọn từng đội hình mẫu và tắt base bất tử. Đồng hồ tính giây trong game từ lúc bắt đầu sinh quái đến khi hết quái. Base bắt đầu mỗi wave với 500 HP. Bài đo tự động ngắm vào tâm quái và bắn đạn thường qua CombatPool theo nhịp pháo 0,3 giây. Cấp sát thương tăng từ 0 lên 3 qua các wave. Thời gian người chơi xoay pháo và bắn trượt sẽ làm thay đổi kết quả.

| Wave | Cấp sát thương | Defense (giây) | HP base còn lại |
|---|---:|---:|---:|
| 1 | 0 | 7.2 | 500 |
| 2 | 0 | 10.3 | 500 |
| 3 | 1 | 12.1 | 500 |
| 4 | 1 | 20.2 | 500 |
| 5 | 2 | 22.7 | 500 |
| 6 | 2 | 27.1 | 500 |
| 7 | 3 | 28.6 | 500 |
| 8 | 3 | 32.8 | 500 |
| 9 | 3 | 36.1 | 500 |
| 10 | 3 | 87.5 | 234 |

Tổng cộng **284.6 giây**. Ở wave 10, thời gian từ khi boss xuất hiện đến khi chết là **70,5 giây** ở cấp 3, base mất 53,2%. Khi đo riêng với pháo cấp 4, boss chết sau **61,7 giây**, base mất 44,8%.

## Kết quả mô hình

| | Số cũ | Số mới |
|---|---|---|
| Thời gian run | ~17.5 phút | ~17.6 phút |
| Base mất máu wave 6 / 9 / 10 | 0 / 0 / 0 | ~15 / ~217 / ~1585 trên 800 |
| Sắt dư cuối game | ~190 | ~12 |
| Mua hết nâng cấp vào | wave 5 | không bao giờ (phải chọn) |

Mô hình **chưa tính** đạn đặc biệt (axit/lửa/băng), sửa base, và nhịp xoay nòng thực tế ⇒ thực tế boss wave có thể dễ hoặc khó hơn chút.

## Cần kiểm chứng khi playtest
1. Wave 1–3 có quá nhàm không? (nếu nhàm: rút đào wave 1–2 xuống 45–50s)
2. Sắt có đủ để thấy tiến bộ mỗi wave không? (nếu thiếu: tăng `veinChance` của Fe trong `TerrainConfig` 0.03 → 0.035)
3. Boss: thắng được khi đã nâng sát thương pháo ≥ cấp 3 + có đạn lửa? Ghi thêm một lượt ngắm tay để đối chiếu với lượt tự động.
4. Pha đào cuối (85–90s) có đủ để xuống tầng KCl (≥ 50) và về không?

> 25/11: mô hình chưa tính đá cứng, oxy và cấp khoan theo tầng. Sức mang trong mô hình tính bằng cục sắt (túi 30 / sắt nặng 3 = 10 cục).

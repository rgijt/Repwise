# Decisions

Choices the owner has approved. Newest last.

- **2026-12-22, weight precision (issue #5):** weights are kept to 0.01 kg and saved as typed. A third decimal is rounded to the nearest 0.01 (`91,234` → 91,23, `91,235` → 91,24). This replaces the earlier 0.25 kg steps.

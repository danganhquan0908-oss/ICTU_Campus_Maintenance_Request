---
title: "ICTU Campus Maintenance — UX Experience Contract (EXPERIENCE.md)"
version: "2.1.0"
design_direction: "Precision Ops Cockpit (v2) — 100% Vector SVG Iconography"
aligned_with:
  - "../PRD_Campus_Maintenance_Request.md"
  - "./DESIGN.md"
---

# 1. Experience Posture & Role Map

Campus Maintenance Requests serves **four distinct daily contexts** from one unified bilingual (`VI / EN`) Web/PWA application, dynamically adapting navigation chrome, accent color (`data-role`), and density per signed-in role:

| Role | Primary Device | Core Job | Signature UX Moment |
|---|---|---|---|
| **Student** | Smartphone (standing in classroom) | Report a classroom fault in `< 60s` and check repair status without needing to sign off | QR-prefilled location + 1-tap Category Tile + Quick-Issue Chip + 5-step Visual Progress Stepper |
| **Coordinator** | Desktop / Tablet | Triage incoming faults, prevent duplicates, assign Team & Priority (`R03`), verify completion & close (`CR-02`) | Left Sidebar Rail + 5-column Kanban / Table Switcher + Stale-Resolved (>3 WD) alert + 2-column Action Drawer |
| **Technician** | Smartphone (walking campus corridors) | Find the exact room, inspect fault photos, start work, log resolution & after-repair photo | Oversized Room Signage cards (`C2 · 201`) + 52px 1-tap Start/Resolve controls + Quick Progress Chips + 3-slot After-Repair Photo Picker |
| **SuperAdmin** | Desktop | Maintain ICTU buildings, classrooms, QR codes, teams, categories, and staff accounts | Tabbed catalog workbench + **Printable Classroom QR Poster** preview & print (`window.print()`) |

# 2. Information Architecture & Navigation

- **Unauthenticated (`/`, `/?qrToken=QR-C2-201`):**
  - Split Hero Card (Brand + Campus Maintenance scope badge + QR Room Landing Card when scanned) paired with `Sign In` / `Student Sign Up` tabs + Dev 1-tap Demo Role Switcher.
- **Student Shell (`data-role="Student"`):**
  - Compact topbar + **Mobile Bottom Navigation Bar** (Desktop top segmented tabs):
    1. **Báo hỏng mới / Report Fault**
    2. **Phiếu của tôi / My Requests** (badge shows count of `NeedsInformation` items requiring reply!)
- **Coordinator Shell (`data-role="Coordinator"`):**
  - **Left Navigation Rail** (collapses to top pill bar on `< 960px`):
    1. **Hàng đợi xử lý / Active Queue** (badge: `Received` count)
    2. **Chờ xác minh đóng / Pending Closure** (dedicated filtered view of `Resolved`, highlighting `> 3 working days` stale items!)
    3. **Lịch sử Đóng & Hủy / Closed & Cancelled History**
    4. **Chỉ số Pilot / Evaluation KPIs (`SM-1..SM-5`)**
  - View toggle inside Active Queue: **Kanban Board (5 columns)** ↔ **Dense Table List**.
- **Technician Shell (`data-role="Technician"`):**
  - Team Banner + **Mobile Bottom Filter Bar**:
    1. **Cần làm / Active (`Assigned` + `InProgress`)**
    2. **Đã khắc phục / Resolved**
    3. **Tất cả / All Team Jobs**
- **SuperAdmin Shell (`data-role="SuperAdmin"`):**
  - Top switcher between **Quản trị Danh mục / Catalog Admin** (Rooms + Printable QR Posters, Teams, Categories, Staff Accounts) and **Bảng Điều phối / Coordinator View**.

# 3. Core Flows & Micro-Interactions

## 3.1 Student 3-Tap Classroom Fault Submission (`R01`, `FR-04`, `FR-05`)
1. **Location (Auto-filled via QR or 2-step Building → Room picker):** When `?qrToken=QR-C2-201` is present, displays a tactile cobalt Location Card (`C2 · Phòng 201 · Tầng 2`) with an optional *"Đổi phòng"* toggle.
2. **Category Icon Tile + Quick-Issue Chips:** Tapping a tile (e.g., *Điện / Quạt / Chiếu sáng*) immediately highlights it with a checkmark and reveals 3–4 contextual quick chips (*"Quạt trần không quay"*, *"Đèn chiếu sáng nhấp nháy"*, *"Ổ cắm mất điện"*). Tapping a chip populates/appends to the description textarea.
3. **Live Guardrails:**
   - Selecting `Room + Category` queries `/api/requests/duplicate-hint` -> renders a non-blocking amber info box with open count ONLY (zero PII per `R05`).
   - Typing description triggers debounced `/api/requests/check-emergency` -> if hazard keywords match (and not excluded like *"cháy bóng đèn"*), reveals the red ICTU Emergency Hotline safety box + mandatory soft-gate checkbox.
4. **3-Slot Photo Picker:** Shows thumbnails immediately via `URL.createObjectURL`, enforces max 3 images (≤ 5MB each), and lets students remove individual thumbnails before sending.
5. **Instant Receipt:** Displays unique `TicketCode`, `Received` badge, visual 5-step tracker, and plain note explaining `CR-02` (no student sign-off required).

## 3.2 Coordinator Triage, Kanban & CR-02 Verification (`R03`, `R06`, `CR-02`)
- **Kanban Columns:** `Received` → `Needs Information` → `Assigned` → `In Progress` → `Resolved`.
- **Priority Accent & Alerts:** Each card carries a 4px left stripe (`Urgent` red, `Routine` amber, `Scheduled` slate), plus compact indicator pills for `OpenSimilarCount`, `RecentClosedFaultCount` (7-day recurrent fault), and `IsStaleResolved` (>3 working days).
- **1-Click Drawer Transitions:** Clicking any card or table row opens the slide-over Action Drawer showing before/after photos side-by-side, role-appropriate forms (`Assign Team + Priority`, `Ask Student`, `Cancel w/ Duplicate Link`, `Verify & Close` / `Return for Rework`), and the immutable `RequestStatusLog` timeline.

## 3.3 Technician On-Site Execution
- **High-Visibility Room Signage:** Top of every card renders a bold room block (`C2 · 201`) + priority badge + access note callout.
- **One-Hand Execution:** `52px` primary button for `Bắt đầu xử lý` (`Assigned → InProgress`); quick-fill chips for intermediate progress notes; `3-slot After-Repair Photo Picker` + required outcome note for `Xác nhận Đã khắc phục` (`InProgress → Resolved`).

# 4. First-Class State Coverage (Edge States)

| State | Behavior Across Views |
|---|---|
| **Loading** | Shimmer skeleton cards matching final layout geometry (no jarring blank white flash). |
| **Empty** | Friendly SVG illustration + plain actionable guidance (e.g., *"Tuyệt vời — không có phiếu nào đang chờ xử lý"* or CTA *"Gửi báo hỏng đầu tiên"*). |
| **Validation Error (`R01`)** | Inline red message anchored directly under the offending field + red field border; **100% of entered draft inputs and selected photos remain intact**. |
| **Emergency Soft-Gate (`422`)** | Smooth scroll to the red Hotline Banner with clickable `tel:` phone link and explicit routine-confirmation checkbox. |
| **Concurrency Conflict (`409`)** | Clear warning toast + inline *"Tải lại phiếu mới nhất"* refresh action inside the drawer without losing visibility. |
| **Permission Denied (`403`)** | Clean error banner + drawer close; forbidden role tabs/buttons are never rendered in the first place. |
| **SignalR Disconnected** | Live dot switches gracefully to reconnecting state while manual *"Làm mới"* stays clickable at all times. |

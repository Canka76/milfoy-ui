# 📝 Milfoy Content & Launch Templates

Copy-pasteable announcement and outreach templates optimized for Reddit, Hacker News, X/Twitter, and Discord communities.

---

## 1. Reddit (`r/Unity3D`, `r/gamedev`) Launch Post

**Title**: We built a 3D exploded viewport for Unity uGUI to visually catch ghost raycast blockers and broken canvas depth [Open Source / MIT]

**Body**:
Hey everyone! 👋 

If you've ever spent 30 minutes trying to figure out *why* a UI button isn't clickable, *which* invisible panel has `raycastTarget = true` stealing clicks, or *how* nested Canvases are sorting, you know the pain of debugging Unity uGUI.

We built **Milfoy** (`milfoy-ui`), a Unity Editor tool that spreads your 2D uGUI canvas layers along the Z-axis in an interactive 3D exploded viewport.

### ✨ What it does:
- **3D Exploded View**: Smoothly adjust layer spacing in 3D to see exactly what's overlapping.
- **Ghost Blocker Detection**: Instantly flags invisible elements (`alpha == 0`) that are blocking touches.
- **AI Diagnostic Cache**: Writes compact UI diagnostics on scene save for agents such as Cursor, Claude, or Antigravity to read.

📦 **Install via OpenUPM**:
```bash
openupm add com.canka.milfoy-ui
```

🔗 **GitHub (MIT)**: [https://github.com/Canka76/milfoy-ui](https://github.com/Canka76/milfoy-ui)

We'd love your feedback, bug reports, and PRs! What's your biggest uGUI pain point?

---

## 2. Hacker News ("Show HN") Post

**Title**: Show HN: Milfoy – UI diagnostic snapshots & 3D inspector for Unity uGUI

**URL**: `https://github.com/Canka76/milfoy-ui`

**Text / First Comment**:
Hi HN! We built **Milfoy** because AI coding assistants (Cursor, Claude, Antigrawal) have to read large raw `.unity` scene YAML files to reason about touch and raycast issues.

Milfoy solves this with a two-pronged approach:
1. **For Humans**: An interactive 3D exploded viewport in the Unity Editor that makes flat uGUI hierarchies instantly inspectable and spots raycast blocker anomalies in real-time.
2. **For AI Agents**: A passive event-driven exporter (`EditorSceneManager.sceneSaved`) that writes a compact diagnostic summary (`.milfoy/ui-context.md`).

It's MIT-licensed and installable via OpenUPM. Curious what challenges you've faced with Unity UI or AI tooling in game dev!

---

## 3. X / Twitter / Bluesky Thread

**Post 1**:
Tired of your Unity uGUI buttons refusing to click and having no idea which invisible panel is stealing touches? 🛑

Meet **Milfoy**: an open-source 3D exploded viewport & AI diagnostic engine for Unity uGUI. 🧵 👇 [Attach GIF banner]

**Post 2**:
🔍 **For Developers**:
Spread your UI canvas layers along the Z-axis in 3D. Instantly spot Ghost Blockers, missing sprites, and sorting overlap issues with real-time diagnostic badges.

🤖 **For AI Agents (Cursor / Claude)**:
Every scene save writes a compact diagnostic summary (`.milfoy/ui-context.md`) your agent can read.

**Post 3**:
📦 MIT License, OpenUPM ready!

Install via OpenUPM:
`openupm add com.canka.milfoy-ui`

Star & contribute on GitHub:
`https://github.com/Canka76/milfoy-ui`

#unity3d #gamedev #madewithunity #indiedev

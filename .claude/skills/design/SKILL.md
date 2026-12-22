---
name: design
description: Design a change before coding it (new feature, behaviour change, new or changed look or UI, or anything touching the protocol, frame loop or autostart).
---
Keep it short. No product code in this phase.

1. Read `docs/DESIGN.md`, `docs/SPEC.md` and the titles in `docs/adr/`.
2. Add or adjust the spec line: what should happen and how we check it.
3. Propose the smallest design that does it: files touched, what is left out. Name one simpler alternative.
4. Costly to undo (protocol, language, dependency, autostart)? Write an ADR from `docs/adr/0000-template.md`.
5. **Visible change** (new design, colours, layout, settings window, README picture): show it first as a picture
   or sketch - a mock-up, or a `--preview` render from a throwaway copy in `work/`. Change nothing in the product.
6. Show the design to the user and ask. Implement, commit or install only after their OK. A plain bug fix
   (restores what was agreed) needs no wait.

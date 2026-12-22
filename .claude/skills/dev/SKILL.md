---
name: dev
description: Implement a designed change or fix a bug in ttdisplay.
---
1. Bug: reproduce or measure it first (`work\ttdisplay.log`, a small test). No fix on a guess.
2. Smallest diff that meets the spec line. No new dependency, option or layer without a reason.
3. Match the style around it. Comment only what the code cannot say.
4. One topic per change. Update `docs/DESIGN.md` if the structure changed.
5. Continue with the `qa` skill.

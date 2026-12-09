# Git workflow

- Default branch: `main`. One branch per feature or fix: `feat/<short-name>`,
  `fix/<short-name>`, `refactor/<short-name>`, `docs/<short-name>`, `chore/<short-name>`.
- Commit only when the user asks. Never push, force-push or rebase shared history unless asked.
- After `git merge --ff-only <branch>` into main succeeds, run `git branch -d <branch>` (safe:
  refuses unmerged work). Force-delete (`-D`) or remote deletion only when the user asks.
- **Conventional Commits**: `<type>(<optional scope>): <imperative summary>`
  - types: `feat`, `fix`, `refactor`, `test`, `docs`, `chore`, `build`, `perf`
  - scopes: `agents`, `domain`, `application`, `infrastructure`, `api`, `web`, `claude`
  - summary ≤ 72 characters, no trailing period; body explains **why**.
  - Example: `feat(agents): add capacity check tool for resource matcher`
- One logical change per commit. Code, its tests and its docs go in the same commit.
- Never commit secrets, `.env` files, local databases (`*.db`), or build output.

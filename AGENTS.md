# Agent Guidelines

Rules for AI agents and contributors working in this repository.

## Project structure

The project structure is described in [PROJECT_STRUCTURE.md](PROJECT_STRUCTURE.md). Read it before starting work and keep it up to date when the structure changes.

## Workflow

- Active development happens in `dev`. Analyze and branch from `dev` unless another branch is named; do not judge the project state by the default branch. Pull requests target `dev`.
- A question or a review request is read-only: answer it without editing code. Report the bugs you find instead of tagging them.

## Rules

- Write comments, documentation, descriptions and Markdown files in English.
- Do not comment obvious code whose logic speaks for itself.
- Mark placeholders and known bugs with `FIXME: <comment>`.
- Mark future tasks and places that require a decision with `TODO: <comment>`.
- Use descriptive names and avoid ambiguous ones.

## Checks

Run the checks of the part you changed before finishing:

- Backend: `dotnet test` from the repository root.
- Workers: `npm run build` and `npm test` in `workers/`.

## Performance investigations

- Check first: the task batch size, data kept in memory until a task ends, HTML parsing, container memory limits.
- The development backend runs `dotnet watch` in the SDK image, so its memory use does not represent production.

## Architecture reviews

- Read the current code first and cite `file:line`; general best practice alone is not an argument.
- Start with the verdict (keep or change), then explain the mechanism behind it.
- Separate what to change now from what can wait, and name the condition that would make it necessary.
- State the cost of every new service, database or dependency. Prefer the existing stack while it is sufficient.
- Say which conclusions were measured or verified and which come only from reading the code.

## TODO / FIXME reports

- Search the source for both tags and read the known issues and plans in `PROJECT_STRUCTURE.md` and `ROADMAP.md`. Skip `bin`, `obj`, `node_modules` and `dist`.
- Report a table sorted by importance: tag, `file:line`, summary, impact.
- For release readiness, assess business logic only: logic that exists in the code but is disabled by configuration is not a gap.
- List missing functionality that has no tag separately.

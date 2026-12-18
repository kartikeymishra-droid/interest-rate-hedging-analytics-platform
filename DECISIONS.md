# Design Decisions

Each entry: what I chose, why, and what I considered instead.

---

## 001 — C# / .NET 8
**Decision:** Build the platform in C# on .NET 8 (an LTS release).
**Why:** Static typing catches type mistakes at build time instead of in production, which matters for code that prices money. .NET 8 is a long-term-support version, so it's stable and supported for years.
**Alternatives:** Python (faster to prototype but type errors only show up at runtime), Java (similar to C#, but this project targets the .NET stack).

## 002 — Split into library / sandbox / tests
**Decision:** One solution with three projects:
- `Pricing.Core` — class library with all pricing math, no I/O
- `Pricing.Sandbox` — console app for trying things
- `Pricing.Core.Tests` — xUnit tests for Core

**Why:** The pricing math stays independent of how it's used. The console app now, and the REST API later, both reference the same library with no rewriting. Dependencies point one way, toward Core, so Core can be tested in isolation, and test code never ships with the product.
**Alternatives:** One big project (simpler at first, but the math gets tangled with UI/API code and is harder to test).

## 003 — Named the console app `Pricing.Sandbox`, not `Pricing.Console`
**Why:** A namespace ending in `Console` collides with `System.Console`, so `Console.WriteLine` can stop resolving inside that project.

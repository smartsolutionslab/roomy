# 0079. Identifiers and text value objects stay hand-written

- **Status:** Proposed
- **Date:** 2026-12-26
- **Deciders:** Heiko Weiß

> **To decide:** leave the repeated identifier and text value objects as they are? **Yes** closes #204 and rejects
> spec 029. **No** means building the source generator and the text helper that spec 029 describes.

## Context and problem statement

Each bounded context has its own identifier and text types, and they must stay separate (ADR-0031). Their bodies are
copies of each other. Issue #204 and spec 029 propose to remove the copies with a source generator for identifiers and
a `RequiredText` helper for texts.

Counted in the code today:

| | Identifiers | Required texts |
|---|---|---|
| Types | **14** (attendance 6, organization 5, identity 3) | **6** (organization 5, identity 1) |
| Identical apart from the type name | all 14 | all 6 |
| Lines per file | 25 | 21 |
| Lines in total | 351 | 126 |

Together that is 477 lines, about 5 % of the roughly 9,000 lines of backend production code (without tests, generated
code and EF migrations). `EncryptedCredential` looks similar but neither trims nor prints its value, so it does not
count. Neither does `StreamId`, which has no conversions and no `TryParse`.

What the copies have cost so far, according to the git history:

- **The rename `…Id` → `…Identifier`, the main argument of spec 029, touched two types**, not all of them. Identity's
  two identifiers were the only ones at that time (`0c07d24`). The same goes for `TryFrom` → `TryParse` (`b26e601`).
- Since then two commits went through all of them: one removed comments, one moved the backend folder. Neither
  changed behaviour, and a generator would not have saved the folder move.
- No fault has come from the copies drifting apart: they are still identical.
- The EF Core conversion, once a further copy per type, already sits in one place (`ValueObjectConvention`).

## Decision drivers

- Simplicity first; no abstraction before it pays for itself (CLAUDE.md).
- The types stay distinct per context (ADR-0031).
- `domain` and `shared-kernel` stay free of frameworks (ADR-0005).

## Considered options

- **A. Source generator plus `RequiredText`** (spec 029).
- **B. `RequiredText.TryNormalize` only.**
- **C. Leave it.**

| | A. Generator | B. Helper only | C. Leave it |
|---|---|---|---|
| Lines removed | about 265 from identifiers, 18 from texts | about 18 | 0 |
| Lines added | generator, attribute, helper and their tests: 200 or more (estimate) | helper and its tests: about 30 | 0 |
| New parts | one project for the compiler (`netstandard2.0`), a Roslyn package to keep up to date, a reference in three domain projects | one class in `shared-kernel` | none |
| A new identifier costs | about 6 lines | 25 copied lines | 25 copied lines |
| Reading an identifier | needs the generated source | open the file | open the file |

In option B each text type still needs its constructor, `From` with its own message, `TryParse` and `ToString`. Only
the blank check and the trim move, and those are two short lines.

## Decision

We propose **option C**. The numbers do not support a tool:

- A generator replaces 14 trivial files that nobody has to change with one non-trivial project that has to follow
  every .NET upgrade. The repository has no generator or analyzer of its own yet.
- The helper adds more lines than it removes.

We look at this again when one of these happens:

- the behaviour of all identifiers has to change, for example a new conversion or a serializer attribute, or
- there are about 25 identifiers, for example after a fourth context.

## Consequences

**Positive**
- Nothing new to build, learn or upgrade. Every type can be read and debugged in its own file.

**Negative / trade-offs**
- **A change to the pattern means the same edit in 14 files.** This is the strongest argument against C: the pattern
  is a project convention, so such a change is possible, and an agent or a person can miss a file. The compiler finds
  a missing member only where something uses it.
- A copied file can keep the old type name in its error message. Nothing checks the text today.

**Follow-ups**
- On **yes**: close #204 and mark spec 029 as rejected, with a link to this ADR.
- On **no**: accept option A in a new version of this ADR and correct spec 029 first: it counts 13 identifiers
  instead of 14, and its rename argument is wrong.

## The types

| Context | Identifiers | Required texts |
|---|---|---|
| attendance (`domain/AttendanceDays`) | `CompanyIdentifier`, `EmployeeIdentifier`, `OfficeIdentifier`, `ReservationIdentifier`, `RoomIdentifier`, `UserIdentifier` | – |
| organization (`domain/Companies`, `Employees`, `Offices`) | `CompanyIdentifier`, `EmployeeIdentifier`, `OfficeIdentifier`, `RoomIdentifier`, `UserIdentifier` | `CompanyName`, `EmployeeName`, `Location`, `OfficeName`, `RoomName` |
| identity (`domain/Users`) | `EmployeeIdentifier`, `KeycloakSubjectIdentifier`, `UserIdentifier` | `DisplayName` |

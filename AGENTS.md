<!-- bmad:context -->
<!-- Verified 2026-12-18 against f6e69cc. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## blog

ASP.NET Core 8 API for the blog: posts, comments, interactions, user profiles, roles and permissions. SQL Server through EF Core, MediatR commands and queries. Part of the `blog-bmad` workspace, whose `AGENTS.md` holds the rules shared with the gateway, notifications and frontend repos.

## Policy

- Never push to `master`; use a branch and a PR with code review.
- Keep `UserProfileController` marked `[NonController]`. Its endpoints have no authorization and expose personal data.
- Return other users' profiles only as `PublicUserProfileDtoRes`, never as a domain entity; adding a field there makes it public.
- Log users by `IdentityId` or Keycloak `sub`, never by email or name.

## Where things are

- Permissions and roles: `Blog.Domain/Authorization/`; seeded in `Blog.DAL/Configurations/RoleSeedConfig.cs`
- Ownership rules: `Blog.Application/Post/PostAuthorization.cs`
- Keycloak user linking: `Blog.API/Authorization/KeycloakUserLinker.cs` and `Blog.Application/Identity/External/`
- Service registration: `Blog.API/Registrars/`. Classes there are discovered automatically, so add a registrar instead of editing `Program.cs`.

## Running and verifying

- Unit tests use an in-memory database that ignores unique indexes, foreign keys and transactions. Check changes that depend on those against the SQL Server container.

## Conventions that differ from defaults

- Check permissions, never role names. Put `[RequiresPermission]` on the MediatR command and the ownership check in its handler, not in the controller.
- A command without `[RequiresPermission]` gets no permission check and no test fails. Add each protected command to `CommandPermissionTests`.
- Return `null` from a handler when something is not found; the controller turns it into a 404.
- Map every new exception type in `ErrorHandlingMiddleware`. It matches the exact type, so unmapped types and subclasses return 500.
- Any change to a post or its comments must remove the `post:{id}` cache entry. Set per-user values such as `CanDelete` after caching, because all users share the entry.
- Code that changes a user's roles must call `IPermissionService.InvalidateAsync`. Code that deletes a user must also remove `external-user:keycloak:{sub}`.

## Known pitfalls

- `DataContext` deliberately does not call `base.OnModelCreating`. Configure Identity keys and indexes by hand in `Blog.DAL/Configurations/`; adding the base call reshapes every Identity table.
- Use only constant values in `HasData` seeds; generated ones create a new migration every time. In hand-written migration SQL, use literal ids instead of C# constants.
- SQL Server rejects a second cascade path to `PostComment`; keep its `UserProfile` foreign key on `NoAction`.

<!-- /bmad:context -->

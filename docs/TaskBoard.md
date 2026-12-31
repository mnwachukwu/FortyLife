# Forty Life — task board

What is in flight or still owed. Finished items are deleted, not ticked — `git log` holds the past.

Procedure lives in `C:\Users\Matt\.claude\playbooks\`, indexed by its own `README.md`. This board
does not repeat it.

## Where this is going

An ASP.NET MVC 5 app on .NET Framework 4.7, untouched since June 2021, becomes a React SPA on
`forty.life` and a .NET 10 API on `api.forty.life`. Forty Life is one of two sites blocking the move
off the old server.

Worked references, in the order they apply:

| | |
|---|---|
| `D:\Repos\Courtney.Care` | the Client/Server split, the .NET 10 API, `client.yml` + `api.yml`, the shared libraries |
| `D:\Repos\KSU_Georgia Hospital Accountability Scorecard` | `compose.dev.yaml`, the dev launcher, the healthcheck cadence |
| `D:\Repos\Pluperfect.Data\Nexus` | `DatabaseStart.WaitAsync`, and `IDatabaseHost` as the SQLite seam |

## Decisions

Settled. Each is recorded beside the work it constrains; these are the ones that span phases.

- **Straight to .NET 10.** Skips the .NET Framework waypoint. The old host is being cancelled, and
  `FortyLife.Core` and `FortyLife.DataAccess` both read `System.Web.HttpRuntime`, so the data layer
  needs re-plumbing either way.
- **Full scope.** Everything in *The work* below, including the card-by-card deck builder.
- **Start clean — no data migration.** No ETL, no local restore, no timezone conversion, no
  Scryfall-id resolution pass over existing rows. Existing accounts and collections do not come
  across and everyone re-registers. ⚠ **This is what deletes the legacy password format**: there is
  nothing to verify, so Argon2id is the only hash, with no `PasswordAlgorithm` column, no retained
  `PasswordSalt`, and no two-format verifier. The EF6 migrations and `SQL Scripts/ResetTable.sql` are
  deleted rather than ported.
- **Ports 6210 client, 6211 API**, per the matrix in `D:\Repos\CLAUDE.md`. Vite pins its port with
  `strictPort: true`.
- **MySQL for the app, SQLite for every automated test**, through `IDatabaseHost`.
- **Full MVC controllers, one file per resource**, with `MapControllers()` the only `Map*` in
  `Program.cs`. No route carries an `/api` prefix — the host says it.
- **No Vite `server.proxy`.** `VITE_API_BASE_URL` points at the API's own origin in every
  environment, and the dev origin is in `Cors:AllowedOrigins`, so development issues the same
  cross-origin preflight production does.
- **Development happens in the containers.** Matt, 30 Dec 2026. `Forty Life Dev.cmd` is the way in,
  and the README should lead with it. Running from source stays supported and is the faster loop for
  pure API work or attaching a debugger, but it is the fallback: it needs a local MySQL with a schema
  and grants of its own, where the container provisions its database, account, and password itself.
  Neither path affects the tests, which are SQLite and need nothing running.
- **Moving the site outranks working APIs.** Matt, 30 Dec 2026: *"getting the site moved is more
  important than working apis. That can be worked out once the site is moved, and anything blocked on
  it can wait until the move."* So the card-data service gates nothing, and card rendering cannot be
  verified against live Scryfall until it is sorted — build it against recorded fixtures and leave
  the live check to its own pass.
- **The spec for the client's appearance is this repository, not the live site.** The five
  stylesheets in `Client/src/styles/legacy/` and the Razor views under
  `Server/FortyLife.App/Views/` define it. The deployed site is no use as a reference: it renders its
  layout but no card data, so the card tables, mana symbols, color pie, and price panels are exactly
  what it cannot show.

- 🔴 **Never call `IsFixedLength()` on a new column.** Pomelo 9.0.0 on EF Core 9.0.23 throws a
  `NullReferenceException` out of `RelationalTypeMappingSource.FindCollectionMapping` while building
  the relational model, which kills the API at startup inside `MigrateAsync` → `HasPendingModelChanges`
  with no indication of which property is at fault. `CardLookup.ScryfallId` and `CachedCard.ScryfallId`
  are `varchar(36)` for this reason. ⚠ `RefreshTokens.TokenHash` and `ReplacedByHash` still carry
  `IsFixedLength()` and work, so the trigger is narrower than "any fixed-length column" and was not
  characterized further — a new column simply does not use it.
  ⚠ **SQLite does not reproduce it**, so the test suite stays green while the app cannot start. Pomelo
  9.0.0 is the only stable 9.x release and is built against EF Core 9.0.0; pinning EF Core to 9.0.0
  did not help, so this is not simple version skew. Found 30 Dec 2026 by bisecting with probe
  entities.

## ⚠ Do first, independent of every phase below

**Rotate the database password.** A SQL Server connection string carrying `User ID=` and `Password=`
is in this public repository's history: `FortyLife.App/Web.config` was tracked and carried it across
seven commits, `9501ea2` (2019-02-13) through `0c6da11` (2021-06-18). `6cd8908` untracked the file,
which stopped the spread and did not remove it.

`mnwachukwu/FortyLife` is public, so treat the password as scraped. No history rewrite — rotation
makes the historical value worthless, and force-pushing breaks clones while GitHub caches old objects
anyway. Starting clean means the new database never uses it.

`tcgPlayerPublicKey` is also committed, in the tracked `Web.Base.config`. It is the client-id half of
an OAuth pair rather than a secret, but it should be rotated with its private half.

**The other credentials are clean.** `App_Data/` has never been committed, so the SMTP password, the
TCGPlayer private key, and both reCAPTCHA keys appear nowhere in the tree or the history. Keep it
that way: this is the only public repository in the fleet.

## The work

### API skeleton — what is left

The project, the props files, the three sibling references, the solution's `shared` folder, the
health endpoint, forwarded headers, CORS, and the three library registrations are in place and
proved. What remains here:

- `/health/ready` — MySQL and the upstreams. Waits on the data layer.
- Health reports **`Degraded`**, not `ok`, when mail has a pickup directory outside Development,
  because the service then accepts messages and delivers none.
- `OriginFilter`, `AntiforgeryFilter` and `AllowedOriginRegistry`. Deferred to the auth phase, not
  skipped: `AntiforgeryFilter` needs `IAntiforgery` and the registry needs the origin list, neither
  of which may be resolved during registration, and there is no mutating endpoint for them to guard
  yet. ⚠ They are not optional once a cookie carries the JWT — see *Auth*.

⚠ **`InvariantGlobalization` is `true`, so accented card names sort by code point.** `Lim-Dûl's
Vault` and `Æther Vial` land where ordinal comparison puts them, not where a collation would. The
alternative is installing `libicu` on the API box. Every sort the API performs names its comparer
explicitly for this reason.

⚠ **`JwtIssuer` is resolved explicitly at startup, and that line is load-bearing.** It validates the
signing key in its constructor — present, and at least 32 bytes — but it is registered with
`TryAddSingleton`, so nothing builds it until the first request that needs a token. Without the
explicit resolve the service starts, reports healthy, and fails for the first person who signs in.
Proved both ways: no key and a 20-byte key each stop startup naming the exact problem; a 32-byte key
starts.

### Data — what is left

`FortyLife.Data` holds the entities, the context, `IDatabaseHost` with its MySQL implementation,
`DatabaseStart.WaitAsync`, and the `Initial` migration. `FortyLife.Data.Tests` proves it on SQLite.
Tables so far: `Users`, `Collections`, `CollectionCards`, `RefreshTokens`. What remains:

- `Decks`, `DeckCards`, and `DeckCmcCounts` — its own table rather than TPH on `Collections`, with
  the CMC curve as a child table because EF6 silently never persisted the old `Dictionary<int, int>`.
  Waits on the deck builder.
- `CollectionViews` — the audit row behind the view counter, with a unique index on
  `(CollectionId, IpHash, ViewedDate)` so one view per address per day is the **database's** rule
  rather than application logic that can race.
- `CardCache` and `SetCache` — ⚠ **store the serialized payload as JSON, not a shredded relational
  model.** Shredding is what made the old one unmaintainable: 60 columns, a `_String` twin for every
  list, and `PrimitiveListHandler`, which could write a comma-joined list and had no parse
  counterpart. A JSON column plus a `FetchedUtc` sweep is the whole thing.
- The `Format` and `Zone` enums are stored **as strings, not ordinals.** CLAUDE.md's rule about two
  copies of an enum applies the moment the client gets one, and a stored ordinal silently reads as
  its neighbor after any reorder.

⚠ **The API now needs a connection string to start at all**, by design — it waits for its database
rather than serving without one. `ConnectionStrings__FortyLife` in the environment on a box;
`dotnet user-secrets` on this machine. Startup fails naming the key when it is absent.

⚠ **The schema tests build tables with `EnsureCreated`, which reads the model, not the migrations.**
So they check the model's constraints and say nothing about whether the migration SQL produces the
same shape. A migration is verified by applying it to a real MySQL, which is a deployment step.

### What the data layer cost to get right

Four things that were not obvious and will recur:

- **Pomelo 9.0.0's floor for `MySqlConnector` is 2.4.0, which carries GHSA-473q-m89c-ghf8.** The
  NuGet audit plus warnings-as-errors turned it into a failed restore rather than something that
  shipped. Pinned explicitly to 2.6.2, the same way the fleet pins MimeKit under MailKit.
- **MySQL has no type that preserves a UTC offset.** `DateTimeOffset` is converted to UTC
  `datetime(6)` by an explicit converter, so the offset is dropped deliberately rather than silently.
  The old schema's problem was not the type but `DateTime.Now`: local, with no offset recorded.
- ⚠ **Analyzers fire on EF's generated migrations** — `CA1861` on the `new[] { … }` that every
  composite index emits. There is no fleet precedent: Nexus is equally strict and simply has no
  composite index. `Migrations/.editorconfig` scopes that one rule off for generated code, rather
  than weakening the project or hand-editing files the next `migrations add` discards.
- **`CA1848` wants source-generated logging.** The database wait therefore lives in
  `Infrastructure/DatabaseStartup.cs` with `[LoggerMessage]` methods, which keeps `Program.cs`
  composing rather than doing.

⚠ `FortyLife.DataAccess` references `System.Web.Mvc` through
`<HintPath>..\FortyLife.App\Bin\System.Web.Mvc.dll</HintPath>` — it reaches into the web project's
*output directory* for a `System.Web` assembly, which is unresolvable on a clean build because
`FortyLife.App` builds after it. Nothing in the new data project references `System.Web` at all.

### Containers — what is left

`compose.dev.yaml`, `Dockerfile.dev`, `Caddyfile.dev`, `.dockerignore`, and `Forty Life Dev.cmd` run
the API, MySQL 8.4, Mailpit, and Caddy. Ports from Forty Life's block: **6211** API, **6212** Mailpit,
**6213** the dev database. What remains:

- **A `.sh` launcher** for macOS and Linux, as the rest of the fleet ships. Not written because it
  cannot be tested here.
- **`compose.yaml`** for the release shape. Arrives with hosting.

#### The client container

- ⚠ **The `web` target copies no source and installs nothing at build time.** `package.json` takes
  `@pluperfect/jwt` and `@pluperfect/hcaptcha` by relative path, and those siblings sit outside the
  build context, so `COPY` cannot reach them — Docker refuses a path above the context. Compose mounts
  them instead and the command runs `npm install` at start, with `node_modules` in the `web` volume so
  every install after the first is incremental. ⚠ This is why a cold start takes minutes and why the
  healthcheck's `start_period` is 10m.
- ⚠ **The client is mounted at `/source/FortyLife/Client`, one level below the siblings**, matching
  the two `..` in its `package.json`. Same reason the API's mount has three.
- Caddy publishes 6210 as well now, and waits on the client being healthy. Its 127.0.0.1 block
  redirects to localhost for the same reason the API's does: the allowed origin and the session
  cookie do not apply to the other name.

#### Things in here that are load-bearing

- ⚠ **Caddy has a pinned address, `172.31.255.210`, and the subnet's `ip_range` starts above it** so
  no other container can be given it. That address is the *only* one whose `X-Forwarded-For` the API
  believes.
- ⚠ **Forty Life's Docker subnet is `172.31.255.208/28`, and the fleet has no registry of these.**
  The first choice, `192/28`, collided with `docketflow-dev` and the network simply refused to
  create. Allocated so far, found by inspecting the daemon rather than by any document:
  `192/28` docketflow-dev, `208/28` **Forty Life**, `224/28` scorecard-dev, `240/28` scorecard.
  Everything else in `172.31.255.0/24` is free, and the wider `172.17-172.23.0.0/16` blocks belong to
  the projects that use the default pool. Worth a matrix in `D:\Repos\CLAUDE.md` beside the port one,
  since the failure is the same shape as two services fighting over a port.
- ⚠ **`ForwardedHeaders:KnownProxies` is configuration, not a constant, and the two deployments need
  opposite values.** Production clears the list, which means believing the header from anyone — correct
  *only* because Kestrel is on a Unix socket, which has no peer address, so filesystem permissions are
  the trust boundary. Behind Caddy over TCP that same emptiness lets anything on the network claim any
  address, so the dev container names Caddy and nothing else.
- **Mail goes to Mailpit, and the pickup directory is not used anywhere.** Matt, 30 Dec 2026: *"any
  mail testing we need to do in this project should introduce mailpit to the container and remove any
  old way of doing it"*. Development points at the shared Mailpit on `localhost:8025`; the container
  overrides it with its own on 6212. ⚠ A pickup directory would win over `MailpitUrl` if one were ever
  set, so do not reintroduce one as a "simpler" default — it silently takes over.
- ⚠ **The siblings are mounted too, and the shape matters.** `Server` mounts at
  `/source/FortyLife/Server` and the three libraries at `/source/Pluperfect.*`, so the project
  references reach them with the same three `..` they use on disk and in CI. One level out and every
  reference resolves to nothing.
- The command overlays source onto the working copy with `tar --exclude=bin --exclude=obj`, so `bin`
  and `obj` stay the container's own and a restart rebuilds incrementally rather than from cold.

#### Proved, not assumed

Restarting the API with the database stopped and starting the database 40 seconds later: the API
logged `Waiting for the database to answer`, then `The database answered after 21s`, then listened —
nothing failed. It waited 21 of the 40 because its own restart spent the rest rebuilding.

⚠ **Still unproven: whether the API sees the real client address through Caddy.** The forwarded-header
configuration is in place and the trusted proxy is correct, but nothing echoes the address back, so
it becomes observable only when rate limiting or the view counter exists. Check it then rather than
assuming it; getting it wrong puts every visitor in one bucket and is silent.

### Application layer — what is left

`FortyLife.Application` holds the card-list DSL, the commander rules, and deck statistics, all pure,
with 35 tests. What remains is the mana-symbol tokenizer, which is the client's job and lives there.

#### Decisions taken while porting, which are product choices

- **Lands are excluded from the average mana value.** 36 lands at zero drags a Commander deck's
  average to about a third of the truth and makes two decks with different spells look alike. The old
  `AverageCmc` field was never populated, so there is no prior behavior this contradicts.
- **At most two commanders**, where the old rule only said "more than one needs Partner". Two is the
  rule the game has.
- **Pairing counts Partner, Friends forever, Choose a Background, and Doctor's companion**, where the
  old code knew only Partner — those others are how two commanders work in Magic now.

#### Bugs found, and what they were

- ⚠ **A plain legendary creature could not command.** Precedence made the condition
  `(¬Legendary ∧ ¬Creature) ∨ ¬canBeYourCommander`, so a commander also had to say "can be your
  commander" in its rules text. Correct is `(Legendary ∧ Creature) ∨ canBeYourCommander`.
- ⚠ **A single illegal commander was never checked**, because the whole block only ran when there was
  more than one.
- ⚠ **A list posted from a browser parsed as one line**, because the split was on
  `Environment.NewLine`.
- **The count token was removed by text, not by position**, so every occurrence of it went.
- `GetCardList` wrote `Environment.NewLine`, so a list round-tripped differently per host.
- The partner check tested `Contains("Partner") && !Contains("Partner with")`, where the second
  clause can never change the answer.

🔴 **Dropped and needs a ruling: the Kenrith exception.** The old code let any number of commanders
through when every one of them had "Kenrith" in its name
(`if (!commanders.All(i => i.Name.Contains("Kenrith")))`). Kenrith, the Returned King has no pairing
ability, so this is not a Magic rule — it looks like a playgroup rule or a leftover test. It is not
in the new code. **If it was deliberate, say so and it comes back.**

⚠ **The deck builder recomputes these statistics in the browser**, so when it lands, one shared JSON
fixture goes into both `FortyLife.Application.Tests` and the client's suite, with a test each
asserting the same numbers. Two implementations of the same arithmetic drift silently otherwise.

The DSL is a published contract and must keep accepting what it accepts: `0x CardName (SETCODE) *F*
*CMDR*`, one card a line, count defaulting to 1, set to the latest printing, and double-faced cards
as `Front Name // Back Name`. It is documented to users in `Help.cshtml`.

### Card data

⚠ **Scryfall chooses the default printing for a bare name, and nothing here may guess it.** A
printing fetched for a named set is the answer for that name *and that set*, never for the name
alone — Black Lotus answers as Vintage Masters, not Alpha. So `ICardStore` splits `SaveAsync` (the
printings) from `SaveLookupAsync` (which printing answered which question), and only a lookup that
was actually made set-less records a set-less row. This is the same mistake as the TCGPlayer
resolver below, and the bulk import will face it again: a bulk file carries every printing and no
opinion about which one a bare name means.

**Live Scryfall for spoilers, bulk for everything else.** Matt, 30 Dec 2026: *"that's exactly how
we'll keep up with spoilers. Anything else can rely on bulk data. Cards don't change once printed
very often."* So the per-request client is the live path and is not a stopgap; bulk fills the cache
for stable sets a few times a month and is additive — the same rows, keyed by Scryfall id, written in
one pass instead of on demand. Bulk also wants indexed columns so search runs locally, which is a
later migration rather than a reshape.

- **A name Scryfall normalizes is not cached under the spelling asked for, in a batch only.**
  `/cards/collection` returns the cards and the misses in separate lists, so a returned card cannot
  be tied back to the identifier that asked for it except by name — and for "Ætherling", which
  Scryfall answers as "Aetherling", that match fails. The card itself is cached under its own name,
  so only the odd spelling refetches. The single-card path records the asked spelling correctly.
  Fixing it means relying on the response preserving the order of the identifiers submitted, which is
  not something to assume without checking.
- 🔴 **TCGplayer is no longer issuing API keys.** Its getting-started page, read 30 Dec 2026, says
  *"We are no longer granting new API access at this time."* Existing keys keep working. So whether
  pricing can ship at all depends on the old account's keys still being valid — the public key is in
  the old `Web.Base.config`, and the private key was in `App_Data/private-key.txt`, which is not in
  the tree. ⚠ If those are gone, pricing cannot be restored and the feature has to be dropped or
  sourced elsewhere. Nothing else in the rewrite depends on it.
- **Pricing answers 503 until `TcgPlayer:PublicKey` and `TcgPlayer:PrivateKey` are set**, and the API
  starts regardless. Keys go in user secrets on this machine and the box's `EnvironmentFile`, never
  in `appsettings.json`.
- **Decision, Matt, 30 Dec 2026: the buy link is the bare product URL** —
  `https://www.tcgplayer.com/product/{tcgplayer_id}`, no affiliate id and no query string. It is
  built from the id rather than read from Scryfall's `purchase_uris.tcgplayer`, which is an affiliate
  link carrying Scryfall's own `subId`. ⚠ **That field also falls back to a name search** when a
  printing has no product (Black Lotus in Vintage Masters answers
  `/search/magic/product?...q=Black+Lotus`), which lands on a different printing — the same class of
  bug as the old product-id resolver. A printing with no product therefore has no link at all.
  It needs no TCGplayer keys, so it works even if the private key is gone.
- ⚠ **The batch limit for `/pricing/product/{ids}` is not documented.** TCGplayer describes the
  parameter only as a comma-delimited list and states no maximum, so `MaxProductsPerRequest` is a
  chosen 100 rather than a published figure. Raise it only against an observed response.

### Auth

- `Pluperfect.Jwt`. The JWT rides in an `HttpOnly` cookie, not an `Authorization` header, so the page
  holds no credential. ⚠ CSRF is therefore mandatory, not optional: `OriginFilter`,
  `AntiforgeryFilter`, and `SameSite=Lax`, all three. There is no bearer-header mode and one must not
  be added.
- **`DbRefreshTokenStore` follows Scry's and PokeStory's**, which already implement this interface
  and agree with each other: one transaction, the revoke-all for a replay inside `RedeemAsync`, and
  the subject reported on every outcome rather than only on `Ok`. ⚠ **Read those two before changing
  this one** — `Pluperfect.Data/Scry/Server/src/Scry.Api/Auth/RefreshTokenStore.cs` and
  `PokéStory/Site/Server/src/PokeStory.Data/RefreshTokenStore.cs`. The one deliberate difference is
  that FortyLife links a rotation by `ReplacedByHash` rather than by row id, so both rows save in one
  call instead of the replacement being saved first for its id.
- ⚠ **Nexus, Scry, and PokeStory also have the endpoint layer** — `Auth/Sessions.cs`,
  `SiteSignInService.cs`, and `Controllers/AccountController.cs`. Read them before writing
  FortyLife's register, login, logout, and refresh actions.
- **Decision: Argon2id at OWASP's headline minimum** — m=19456 (19 MiB), t=2, p=1, 16-byte salt,
  32-byte hash, stored in PHC string format (`$argon2id$v=19$m=...,t=...,p=...$salt$hash`). OWASP
  rates its five listed configurations as equal and says a hash should take under a second. ⚠ Not
  Docketflow's 1 GB and eight lanes, which is ~54× the memory on an endpoint anyone can reach.
  The work factors are stored with the hash so they can be raised later; `NeedsRehash` reports an
  older hash so a login that already holds the plaintext can re-hash it, which is the upgrade path
  OWASP describes.
- **Decision: confirmation and reset links are protected payloads, not rows**, after PokeStory's
  `SiteTokens`. One protector per purpose, so a confirmation token cannot be spent as a reset.
  ⚠ **The reset token carries a fingerprint of the hash it was issued against**, which is what makes
  it single-use with nothing stored: spending it changes the hash, so the second attempt fails for
  the same reason an expired one does. Changing a purpose string invalidates every outstanding token
  of that kind.
- **Decision: a reset confirms the address and ends every session.** The link only reached a mailbox
  that owns the address, and whoever knew the old password is signed out — the security stamp changes
  and every refresh token is revoked.
- **Decision: `forgot-password` and `resend-confirmation` always answer 202**, whether or not the
  address exists, so neither can be used to enumerate accounts. ⚠ **`register` cannot do this** and
  says "that email address already has an account", as PokeStory does — the address has to be
  reusable by its owner, so the refusal has to be visible. That is the one enumeration vector left
  open on purpose, and the per-IP rate limit is what bounds it.
- ⚠ **Only a confirmed address is sent a reset.** Confirming is what proves the address belongs to
  the person asking; sending a reset to an unconfirmed one would let a mistyped registration be
  taken over by whoever owns the address that was actually typed.
- **Decision: lockout lives on the user row, rate limiting covers the rest.** `LockoutEndUtc` and
  `FailedLoginCount` were already on `User`, so per-account lockout is five failures then fifteen
  minutes. ⚠ Those counters only throttle accounts that exist, so a per-IP fixed window of 20 a
  minute on the auth routes is what stands between an attacker and an unlimited sweep of guessed
  addresses. PokeStory throttles in memory by email instead and has no such columns.
- **Decision: deny by default**, as Scry does — `SetFallbackPolicy(RequireAuthenticatedUser())`, so
  a route is public only with `[AllowAnonymous]`. The card, price, and health routes carry it.
- ⚠ **`/auth/me` always answers with an object**, never an empty 204. `Ok(null)` on an
  `ActionResult<T>` becomes 204, which gives the client two shapes to handle for one question. It
  also re-reads the user, so a deleted account reports signed out. Scry's `MeView` is the model.
- ⚠ **Validation attributes on a request record go on the constructor parameters, not `[property:]`.**
  MVC throws `InvalidOperationException` rather than ignoring metadata a record moved onto its
  properties, so every request to that action is a 500. Caught by `FortyLife.Api.Tests`.
- Gone by construction: the open redirect at `AccountController.cs:87`, and the `MemoryCache` holding
  fully-materialized users including `PasswordHash` and `PasswordSalt` for seven days.
- ⚠ The client holds nothing in `localStorage` or `sessionStorage`. `createAuthClient` from
  `@pluperfect/jwt` replaces a hand-rolled fetch wrapper; its single-flight refresh is load-bearing,
  because six concurrent 401s without it look like a stolen token being replayed and revoke every
  session.

### Endpoints

One controller file per resource: health, auth, account, profiles, cards, sets, collections, decks,
lists, contact. Attribute-routed.

- Collection and deck writes are one transaction on one `DbContext`. The old
  `AddOrUpdateUserCollectionCard` deletes through a second nested context that commits independently,
  so a failure between the delete and the re-insert loses the user's whole collection.
- Import (resolve against Scryfall) and save (write) are separate endpoints. That split is what makes
  a 100-card save fast and the card-by-card builder possible.
- Private collections and profiles answer **404, not 403** — a 403 confirms the thing exists.

### Client

React 19 + Vite + TS + `react-router-dom`, one hand-written `index.css` driven by `:root` custom
properties. No Tailwind, no CSS modules, no component libraries — matching `Compass.Site`.

- Keep the visual identity: the Bootswatch Darkly palette as tokens, Lato self-hosted via
  `@fontsource`, and the four icon fonts (Mana, Keyrune, MPlantin, Open Iconic) shipped **woff2 only**
  — there are currently nineteen files across five formats.
- Port the four bespoke stylesheets, which are already custom-property-driven: the animated Black
  Lotus loader, the color pie, the double-faced card flip, and the foil rainbow. ⚠ `RainbowText.css`
  is 790 lines of `nth-of-type` delay rules and collapses to one `calc(var(--i) * -0.2s)`.
- ⚠ **Symbol rendering is a component, not string replacement.** `RenderManaSymbols` is ~55 chained
  `.Replace` calls emitting markup through `@Html.Raw`. One regex over `\{[^}]+\}` and a lookup,
  returning `ReactNode[]` so React escapes the text halves for free. Loyalty abilities get a separate
  pass anchored to line starts; the current code matches `+1:` inside reminder text.
- ⚠ **Markdown never becomes an HTML string.** `MarkdownHelper.RemoveProhibitedTags` is a denylist
  stripping only `<script>` and `<style>`, applied to user-authored collection descriptions before
  `@Html.Raw` — live stored XSS. The server returns the source; the client renders to React elements
  and rejects any link scheme that is not http, https, or mailto. ⚠ Do not copy
  `Compass.Site/src/components/Markdown.tsx` wholesale: it uses `dangerouslySetInnerHTML` correctly,
  because its input is trusted, and Forty Life's is the opposite. Make it an oxlint error.
- `TempData["AlertMsg"]`, raw Bootstrap HTML built by string concatenation with server error text
  interpolated in, becomes `{ severity, message }` with the banner owned by the client.
- Paging. `CardSearchRequest`, `CardListRequest`, and `CardPrintingsRequest` all drain Scryfall's
  `has_more` into memory server-side, and the spoiler page renders a whole set at once.
- Mobile: every page works at 360px, and the nav collapses to a hamburger with the pathname effect
  that closes it on client-side navigation. **Done for the shell** — the breakpoint is 52rem, chosen
  for this bar's link count rather than copied.
- **Decision: woff2 where it exists, woff for MPlantin, open-iconic still undecided.** Only `mana`
  and `keyrune` ship a woff2, and both are wired as woff2. `mplantin` has no woff2 and is wired as
  woff — it styles only the numeral inside a loyalty badge and already falls back to
  `Garamond, Palatino, Times, serif`, so converting it is cosmetic and cheap to do later.
  ⚠ **`open-iconic` is still unwired and undecided**: the client draws its icons as inline SVG the
  way `Pluperfect.dev` does, so it may not be needed at all. ⚠ Nothing has been deleted or
  converted; all nineteen files are still there.
- ⚠ **The vendored `mana.min.css` and `keyrune.min.css` had their `@font-face` repointed** at
  `/fonts/*.woff2`. Their own paths were `../fonts/mana.eot`, which resolves to nothing from
  `src/styles/vendor/` and named no woff2. Their 141 and 269 class rules carry the glyph mappings
  and are untouched. ⚠ `mana.min.css` also declares MPlantin's face, which is why that font is
  reached through a stylesheet named for a different one.
- **Symbol rendering is done**, split as `components/symbols.ts` (the lookup, no JSX) and
  `components/Symbols.tsx` (`OracleText` and `ManaCost`). ⚠ The loyalty pass is anchored to the
  start of a line and takes only `+N:`, `-N:`, and `0:`, so `{R}: All creatures...` is read as an
  activated ability rather than a loyalty cost, and a `+1/+1` inside reminder text draws nothing.
  Scryfall writes the minus as U+2212.
- 🔴 **These 23 cases were verified by running the lookup, and are the Jest test set when Jest is
  wired**: the eight symbol shapes (`{R}`, `{2}`, `{T}`→tap, `{Q}`→untap, `{W/U}`, `{R/P}`, `{2/R}`,
  `{1/2}`→`1-2`), two unknown symbols staying as text, Jace's four loyalty shapes, Kenrith's three
  mana-symbol lines, reminder text, a bare `3:`, and `+21:` being past the font's glyph range.
- **The ports are claimed and in use: client 6210, API 6211.** ⚠ `D:\Repos\CLAUDE.md` still says
  FortyLife's block is "held for its rewrite" and that it "runs on the ports in its own config" —
  that row is now stale and wants updating.
- Legacy redirects for the five old query-string URLs, or every existing bookmark lands on the 404.

### Client, still owed after the shell

- Symbol rendering, the markdown renderer, and the four bespoke stylesheets — all still as described
  above, none started.
- The pages behind the nav. `/cards` is **done** — search with an `AbortController` per query, and
  a detail page with faces, legality, and prices. ⚠ **`/spoilers`, `/collections`, `/about`,
  `/contact`, and `/account` are still linked and still fall through to the 404.** ⚠ Of those,
  **`/spoilers` and `/collections` have no API behind them at all** — only `/cards`, `/prices`,
  `/auth`, and `/health` exist, so those two are server work before they are client work.
- ⚠ **The markdown renderer is still owed**, and it is the live stored XSS on the old site. Nothing
  on the client renders user-authored text yet, so nothing is exposed today — but collections are
  where that text lives, and the collections page is the next thing that would need it.
- `VITE_HCAPTCHA_SITE_KEY` is unset, so `register` sends no captcha token. Development bypasses the
  check, so this works now and fails the moment it is deployed. ⚠ The key has to be set before the
  client is published, and the failure is a validation error on the form rather than anything louder.
- Jest unit tests and Playwright journeys, per the two-kinds-of-test convention. None written yet.

### Open — needs Matt

- **A bare count does not parse, and never has.** `4x Lightning Bolt` works; `4 Lightning Bolt`
  parses as a card named "4 Lightning Bolt", count 1, which then fails to resolve. Confirmed against
  the running container with a pasted list, and confirmed in both parsers: the new
  `CardList.ParseLine` requires the first token to end in `x`, `X`, or `*`, and
  `CardListParsingEngine.ParseCardList` required exactly the same. ⚠ Not a regression — the format
  has always been documented as `[0x] cardname [(setcode) *F* *CMDR*]`. Worth raising because a bare
  count is what MTG Arena and MTGO deck exports produce, so it is the most likely thing to be pasted.
  ⚠ The reason it cannot just be added: a leading bare number is genuinely ambiguous, because card
  names begin with one — `1996 World Champion` would become 1996 copies of "World Champion".
- **A visitor is shown the view count from before their own visit.** The increment is an
  `ExecuteUpdateAsync` and the already-loaded entity still carries the old value when it serializes,
  so the first visitor to a collection sees 0. The stored count is correct, and the owner sees the
  true total. Defensible as "views before you", but it is a choice rather than an accident.

### Collections and Markdown — done

- **Writes are one transaction on one `DbContext`.** Saving a card list deletes and re-inserts inside
  `BeginTransactionAsync`, so the two commit together. The old `AddOrUpdateUserCollectionCard` deleted
  through a second nested context that committed on its own, which lost the whole collection when the
  re-insert failed.
- **A save replaces the list rather than merging it**, because the client holds the authoritative list
  and a merge cannot express a removal. ⚠ Saving an empty list therefore empties the collection, and
  there is a test for exactly that.
- **Import and save are separate endpoints**, as planned: `POST /collections/import` resolves a pasted
  list against Scryfall and writes nothing. That split is what keeps a hundred-card save off the
  network while a transaction is open.
- ⚠ **A name Scryfall does not know is still saved**, without a printing. A typo or a very new card
  must not be silently dropped out of somebody's list.
- ⚠ **`CardList.Parse` already existed** in `FortyLife.Application`, with tests, and already fixed the
  two parser bugs worth knowing about: the old one split on `Environment.NewLine`, so a list pasted
  with Unix line endings parsed as a single line, and it stripped the count with `Replace`, which hit
  every occurrence of the token rather than the leading one.
- **Private collections answer 404 to everyone but their owner**, including signed-out visitors, and
  the view count rises for visitors only. Both have tests.
- **The Markdown renderer produces React elements and never an HTML string.** `rehype-raw` is
  deliberately absent, so raw HTML in a description is text; `react/no-danger` is an oxlint error so
  the shortcut cannot be taken later. ⚠ Do not switch to `marked`, which `Compass.Site` uses correctly
  for its own trusted content — this input is a stranger's.
- 🔴 **These verifications were run and are the test set when Jest is wired.** Eighteen link cases:
  `javascript:` in four letter cases, with leading spaces, and split by tab, newline, carriage return,
  and NUL; `data:`, `vbscript:`, `file:`, `ftp:`, and `blob:`; and http, https, mailto, a relative
  path, and a query-plus-fragment surviving intact. Then eleven rendering cases checked by extracting
  every tag and attribute that actually renders — a raw `<script>`, `<img onerror>`, `<svg onload>`,
  `<iframe>`, `<style>`, an inline `<a onclick>`, two quote-escape attempts, and both bad link schemes
  — with the result that only allowed elements render and no event-handler attribute appears on any of
  them.

### Deck builder

⚠ **Last, and behind an unlinked route**, so everything else can go live without it. It is the
largest piece of new work here and the only one with no existing behavior to check against — all four
controller actions are `return View()` and two of the three views are empty.

Three columns on desktop, tabs narrow. Search-and-add with an `AbortController` per keystroke; zones
(main, sideboard, commander, maybeboard) with HTML5 drag **and** a "Move to…" menu on every row,
because drag alone is unusable without a mouse; statistics recomputed in the browser from the shared
fixture's functions.

### Content

- **Contact is done**, as a form plus `POST /contact`, after `Pluperfect.dev`'s `ContactController`.
  The scaffolding's Microsoft address and `example.com` addresses are gone and no address or phone
  number replaced them — ⚠ **if Forty Life should publish a postal address or phone number, nothing
  on the page does.** The form is the only channel.
  - 🔴 **`Contact__Recipient` must be set on the box.** Unset, the endpoint answers 503 saying so
    rather than accepting a message and dropping it, which is why it is not validated at startup —
    an unset recipient must not stop the API booting. Development uses `contact@forty.life` in
    `appsettings.Development.json`, which is safe because Mailpit delivers nothing.
  - Mail composes inline with `WebUtility.HtmlEncode` at every substitution, matching `AccountMail`;
    Forty Life keeps no mail templates on disk, unlike `Pluperfect.dev`.
  - Rate limited to **3 per 10 minutes per IP**, tighter than the auth routes': a person sends one
    message, and anything faster got past the captcha.
- **About is done**, ported to `src/content/about.ts`. Two MVC claims are gone rather than pending:
  card suggestions with their "Maybe" category (the cut feature), and "hosted on a dedicated GitLab
  instance" (it is GitHub, which that sentence's own link said). The caching claim was listed here as
  false and **is now true** — the card cache landed earlier in this rewrite.
  - ⚠ **Five aims are marked pending and do not ship.** `about.pending.ts` is imported only behind
    `import.meta.env.PROD`, which Vite folds to a constant, so the whole module is dropped from a
    production bundle — a runtime filter alone left the strings in the JavaScript, where anyone
    reading it finds a promise nobody is keeping. Verified by grepping `dist/`.
  - **Decision, Matt, 30 Dec 2026, on the companion mobile app: _"keep the note - it will be a
    separate app instead of part of this"_.** So it ships rather than being held back — it is a real
    plan, just not this repository's — and the copy says it is a separate app rather than part of
    Forty Life itself. ⚠ Nothing in this rewrite builds it, and no phase should grow to.
  - 🔴 **Still open, and still a promise rather than just unwritten code: comments and votes on
    public lists.** No comment or vote table exists in the data model; `Collection` carries only
    `IsPrivate` and `Views`. It stays invisible in production until it is either planned or dropped
    from the copy. The other three held-back aims are ordinary unbuilt work — the deck builder,
    twice, and TCGplayer keys.
- `Home/Help.cshtml` links a Markdown specification with an empty `href=""`.
- `Home/Index.cshtml` carries a hardcoded changelog dated 3.27.2019 with a comment apologizing for
  being hardcoded. It becomes data in `src/content/`, or it goes.
- Copy lives in `src/content/*.ts` as typed data, with anything placeholder marked and filtered out of
  production builds.

### Mail and captcha

- `Pluperfect.Mail` over Postmark. ⚠ No SMTP client is written and no mail seam is invented — a
  hand-rolled `IMailer`/`MailRequest` is a local copy to delete, not something to author. Note
  `DOTNET_FRAMEWORK_TO_LINUX_PLAYBOOK.md` §5 still says the library does not exist yet and tells you
  to define those types; `ADOPTING_SHARED_LIBRARIES.md` supersedes it.
- **Mailpit everywhere but production.** `Pluperfect.Mail` offers two transports and picks in this
  order: `Mail:MailpitUrl`, then `Mail:ServerToken`. Forty Life uses the first for development and
  the second for a box.
  **Mail is proven.** Registration, confirmation, and password-reset messages all reached Mailpit,
  and so did a contact message whose every field carried markup — `<script>`, `<img onerror=>`, and
  an ampersand all arrived encoded, with `From: no-reply@forty.life` and the visitor on `Reply-To`.
- `From:` becomes `no-reply@forty.life`. Today it is `no-reply@mail.tm14.life`, a domain nobody owns,
  which can never authenticate. `App_Data/smtp-pwd.txt` is deleted, not migrated.
- `App_Data/ActivationEmail.html` is a content template trapped in a gitignored secrets folder, so a
  fresh clone cannot send mail. It is committed, and gains `WebUtility.HtmlEncode` at every
  substitution — the user-controlled display name currently goes in raw.
- Registration commits the user and token in a transaction, then **enqueues** the mail. Today an SMTP
  failure after `SaveChanges()` is swallowed and reported as "that email is already registered",
  which is both a lie and unrecoverable.
- `Pluperfect.hCaptcha` replaces reCAPTCHA on `register`, `resend-activation`, `forgot-password`, and
  `contact`. ⚠ **hCaptcha has no score** — the current `score > 0.5m` threshold is dropped, not
  translated. The three Vite mitigations (dedupe React, exclude both packages from pre-bundling, build
  both siblings before installing) are all required and all fail silently.

### Tests

- **`FortyLife.Api.Tests` exists**, hosting the real API over SQLite with
  `WebApplicationFactory<Program>`, after `Scry.Api.Tests`. ⚠ Its database host keeps one connection
  for the whole host, unlike `FortyLife.Data.Tests`'s per-instance one, because every scope the API
  creates has to see the same database.

- **Server:** NUnit on SQLite through `IDatabaseHost`. A fresh clone runs them with no database
  server, no password, and no environment variable.
- **Client unit:** Jest in jsdom, mocking the API, the router, and child pieces the unit does not own.
- **End to end:** Playwright against the built client, the real API, and SQLite, mocking only outside
  services — here, hCaptcha. ⚠ CI never runs it automatically: a separate `e2e.yml` on
  `workflow_dispatch` alone, after `KSU_EuroSoft/.github/workflows/e2e.yml`.

### CI and deploy artifacts

- 🔴 **The unit has to persist the Data Protection key ring**, or every confirmation and reset link
  stops working on each restart and every session is dropped. ASP.NET warns about it at startup
  rather than failing, so the symptom is "all my links are invalid" with a green health check.
  `StateDirectory=fortylife-api` plus `Environment=HOME=/var/lib/fortylife-api` gives the default
  file-system repository a stable home. ⚠ The dev container logs this warning now and keeps its keys
  only in the container's writable layer: a `docker restart` keeps them, recreating the container
  does not.

- `client.yml` and `api.yml`, one workflow per concern so each gets its own badge, **and the badges go
  in the README in the same change**. Name each workflow for its concern, because the badge renders
  that name.
- ⚠ Check Forty Life out into a subdirectory and the three siblings beside it, or every relative path
  resolves to nothing. ⚠ The checkout depth must match the `..` count in the references, and a `run:`
  step reaches a sibling through `$GITHUB_WORKSPACE`, never a counted `..`.
- ⚠ Assert both that the libraries built `bin/Release` **and that they produced no `bin/Debug`** — a
  broken solution build produces both, so checking only for Release passes while the bug is live.
- ⚠ Never bump an action major to match a neighbor. Resolution happens before any `if:` is evaluated,
  so a tag-only step can break every push in the repository.
- `deploy/api.forty.life.caddy`, `deploy/fortylife-api.service`, an activate script that validates its
  sha argument and rolls back on a failed health check, and `deploy/forty.life.caddy` for the client.
  Kestrel on a Unix socket under `RuntimeDirectory=`; ⚠ no CORS headers in the Caddy fragment, because
  the application owns CORS and a duplicated `Access-Control-Allow-Origin` is rejected outright.
- Run `node C:\Users\Matt\.claude\playbooks\tools\lint-workflows.ts` and `audit-deploy-parity.ts`
  before calling the workflows done.

### Hosting

`SERVER_PLAYBOOK.md`, after everything above. Deploy on a `v*` tag only; `workflow_dispatch` runs
every check and deploys nothing.

## Open — needs Matt

- ⚠ **Decide whether to rotate the dev database password in `.env.dev`.** It was printed into a
  session transcript on 30 Dec 2026 by `docker compose config`, which renders every service's
  resolved environment, not just the one being inspected. The container binds to `127.0.0.1:6213`
  and `.env.dev` is gitignored, so nothing left this machine and nothing is in the repository.
  Rotating means editing `.env.dev` and running the launcher again, which recreates the database
  container. ⚠ Filter `docker compose config` to the service in question, or do not run it.

- ⚠ **Those Dependabot bumps are half-applied on `main`, and this predates the move.** Only
  `packages.config` was updated — the `.csproj` HintPaths were not. So `main` asks for
  `Newtonsoft.Json 13.0.1` while the csproj still points at `packages\Newtonsoft.Json.12.0.1\`, and
  the same for `Microsoft.Owin 4.2.2`, `Microsoft.Owin.Security.Cookies 4.2.2`, and
  `Microsoft.AspNet.Identity.Owin 2.2.4`. It builds today only because the old package folders are
  still on disk; a clean clone plus `nuget restore` would fetch the new versions and miss them.
  Left alone deliberately: editing HintPaths on a project that publishes over Web Deploy to a live
  site is a deployment-shaped risk, and the whole legacy tree is deleted at cutover. Worth knowing
  if any build of it is ever needed from clean.

- 🔴 **The old TCGplayer private key, if it still exists.** TCGplayer no longer grants new API
  access, so a lost key cannot be replaced and pricing has to be dropped. The public key is in the old
  `Web.Base.config`; the private key lived in `App_Data/private-key.txt` on the old server and is not
  in the repository. Pricing answers 503 until both are set, and nothing else waits on it.
- **An hCaptcha site key and secret** for `forty.life`, before the captcha-gated forms work outside
  development. The published test key covers development.
- **A Postmark server token** (not an account token) and `forty.life` verified with its DKIM records
  published, before mail leaves the pickup directory. Set in the box's `0600` `EnvironmentFile`, ⚠
  never in a CI secret — CI has no reason to send mail.
- **`Jwt__SigningKey`**, at least 32 bytes, in the environment. Development runs on the library's
  development key.
- **DNS for `api.forty.life`**, before the first deploy.
- **The database password rotation** at the top of this board, which is independent of all of it.
- **Whether the deployed site is serving injected content.** A fetch of `https://forty.life/` returns
  a block of unrelated external shoe and jersey links in the page HTML. `Views/Home/Index.cshtml`
  contains nothing of the sort, so it is either injected into the deployed files or added by the
  host. Unverified, and it does not change any of the work above, since the new site is built from
  this repository and the database starts empty — but a public site serving spam is worth knowing
  about, and the old box is being decommissioned either way.

## Suggestions for the shared libraries

Not Forty Life's to change — an edit there reaches every consumer — so recorded for Matt to decide.

- **`Pluperfect.Jwt` cannot guarantee its own signing-key check fires.** `JwtIssuer` validates the
  key in its constructor, and its comment says so explicitly: *"Checked here rather than left to the
  first login."* But `AddPluperfectJwt` registers it with `TryAddSingleton`, so for a consumer that
  never resolves it at startup the check happens on the first sign-in instead — which is the outcome
  the comment exists to prevent. `PokéStory` and `TabletopGameTracker` will hit the same thing as
  they adopt it. An `IValidateOptions<PluperfectJwtOptions>` enforcing presence and length, or a
  one-line hosted service that resolves `JwtIssuer`, would make the guarantee the library's rather
  than each consumer's. Forty Life resolves it explicitly in the meantime.
- **`ADOPTING_SHARED_LIBRARIES.md` does not mention `Mail:MailpitUrl`.** The library has three
  transports; the playbook's configuration table lists two, so Mailpit is discoverable only by
  reading the library or by triggering the startup error, which is how it surfaced here.

## Playbook corrections found while reading

Not Forty Life's work, but recorded so they are not rediscovered:

- `MVC5_TO_REACT_PLAYBOOK.md` §3.5's auth-mechanism list predates `Pluperfect.Jwt` and still files
  bearer tokens under "a redesign, not a port. Treat as its own project." It should point at
  `ADOPTING_SHARED_LIBRARIES.md`, say the JWT rides in a cookie, and say that CSRF is therefore
  mandatory rather than conditional on keeping cookie auth.
- `DOTNET_FRAMEWORK_TO_LINUX_PLAYBOOK.md` §5 tells the reader to author `IMailer`, `MailRequest`, and
  a `FileMailer` because `Pluperfect.Mail` "does not exist yet". It shipped. An agent following §5 in
  good faith writes exactly the types the adoption playbook then asks it to delete.

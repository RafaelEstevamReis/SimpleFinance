# AGENTS.md — Simple.Finance WebApi

Guidance for AI agents **using this API** to run someone's personal finances on their behalf.
For how the service is built, see the repository root `AGENTS.md`.
The shape of every endpoint is in `/swagger`; the tool catalogue is `tools/list`. Neither is repeated
here — this document is what those two cannot tell you.

You are handling real money records for one person. Nothing here is reversible by an administrator:
there is no delete, no undo and no support desk. Prefer asking the user over guessing, and prefer
adding a correcting record over rewriting history.

## The mental model

```mermaid
graph LR
  W["Wallet<br/>where the money is"] --> T["Transaction<br/> one movement"]
  C["Category<br/> expense or income"] --> T
  P["Person<br/> who with"] --> T
  T --> B["Balance<br/> settled and projected"]
  T --> X["Transfer<br/> a linked pair"]
  T --> L["ChangeLog<br/> what changed"]
  P --> I["Invoice<br/> the document"]
  I -.->|settled by| T
```

- **Wallet** — a place money sits: checking account, savings, cash, a card, a broker. It owns a
  `baseCurrency` and every balance is expressed in it. `externallType` is an integer stored and
  returned untouched, for a client to record *what kind* of account it is; nothing here reads it.
  An **investment** wallet is still only the sum of its transactions: nothing is marked to market, so
  the yield has to be entered by hand as income rows, or the wallet reports what was deposited
  instead of what it is worth.
- **Category** — what the money is *for*, and the single source of truth for the **sign**.
  `isExpense: true` makes values negative, `false` positive. `monthlyBudget` is a **limit, not
  money**: positive even on an expense category, `0` means none, and nothing compares it to anything.
- **Person** — the counterparty: employer, landlord, market, a friend. Optional.
- **Transaction** — one movement, carrying two dates and two values (see *The three dates*).
- **Transfer** — money moving between two wallets. It is **two linked transactions**, never one.
- **Invoice** — a commercial **document**: what was billed, line by line. It moves no money by itself.

## Getting in

`POST /api/account` (anonymous) returns a **Key** (GUID), shown **once** and unrecoverable. Whoever
holds it has full access to that person's finances. Send it on every other call as
`X-Api-Key: <guid>` or `Authorization: Bearer <guid>` — same Key, whichever envelope your client
offers. One account is one isolated database; accounts cannot see each other, and the finance
database is created lazily on the first call that touches finance data.

## Two ways in: REST and MCP

The same account, the same database and the same rules are also served as an **MCP server over
Streamable HTTP at `POST /mcp`**, with the same Key. Everything written here applies word for word —
the tools call the same library. What the tool catalogue will not tell you:

- **The MCP surface is not a mirror of the endpoints.** It exposes the operations an agent performs,
  so several cuts this document tells you to compose by hand are a single tool, and totals are
  computed on the server instead of travelling row by row.
- **Lists answer lines, not records.** A line is `id`, `date`, `text`, `value` (plus the wallet and
  category it belongs to), and the row's state is a **prefix on the text**, the convention the desktop
  client uses on its grids: `[Pd] ` paid, `[Rv] ` reversed, **nothing at all** for a bill still to pay —
  so no prefix plus a past date means overdue — and `◀ `/`▶ ` for the leg leaving a wallet and the leg
  entering one. `dueDate` shows up only when it is **not** the date above — a bill paid late, an
  installment charged before its due day — so a write that moved only the due date still shows its
  work. The full record, with both dates, both values and the counterparty, is what `get_transaction`
  answers — with its dates and values **folded by what happened**, each decided on its own: a row
  that did not happen carries only the due side, one that happened as agreed only the effective
  side, one that happened differently both. That is MCP only; the REST endpoint keeps all six
  fields. For several rows at once there is `get_transactions`,
  which takes the ids and the **field groups** you want and leaves everything else out of the JSON —
  that is how you verify a batch of writes without paying for a dozen whole records, and its
  `description` is the raw text, with no prefix on it to confuse with the content.
- **Reads are capped** and say so when they cut. The HTTP API has no pagination on purpose; a tool
  answer lands in a context window, so keep searches narrow and ask for totals when you want totals.
- **The server keeps nothing between calls** (stateless by design) except a statement staged for its
  commit, which expires on its own. Anything you must remember across sessions goes into a preference —
  one setting per name, never a JSON blob.
- Writes of one account are serialized, so parallel tool calls on the same person do not race.

Account creation and the liveness check are HTTP only.

## Money rules you cannot fight

The library validates by throwing and the API answers `400` carrying the original message. Read that
message: it names the field. These are guardrails, not obstacles to route around.

- **Send positive amounts.** The sign is forced from the category; `150` and `-150` on an expense
  category both store `-150`. The **invoice total is the exception** — see *Invoices*.
- **`categoryId` must not be zero** on a transaction: a movement with no category is a transfer, and
  transfers are their own thing. **`dueValue` must not be zero.**
- **`paymentCurrency` must equal the wallet's `baseCurrency`** (send it empty to inherit), and
  **balances never cross currencies**. With BRL and USD wallets there is no single total — say so
  instead of adding numbers that do not add.
- **A category's `isExpense` never changes** after creation. Create another category.
- **No money record is ever deleted.** `isDeleted` is a flag nothing filters by, so *you* decide
  whether to show those; transactions cannot even be flagged — undo one by setting it `Reversed`.
  The exceptions are not money: a scenario is a draft and really deletes, an invoice **line** really
  deletes, an invoice **header** is only hidden.
- **Nothing is deduplicated.** Posting the same expense twice creates two expenses.
- **Names are required** everywhere, and so is a transaction's `description`. An invoice's `number`
  is the exception: a `Draft` has none yet.
- Dates travel in **UTC**. "Today" for a balance is the UTC day, which near midnight is not the
  person's day.

## The three dates — this is the whole model

| Field | Meaning |
|---|---|
| `dueDate` + `dueValue` | what is **owed**, and when. The plan |
| `paymentDate` + `paidValue` | what was **actually paid**, and when. The cash |
| `status` | `Unpaid`, `Paid` or `Reversed` |

`paidValue` may differ from `dueValue` — that is how interest, a discount or a partial payment is
recorded. Settled balances always use `paidValue`. Every read also carries `effectiveDate`
(`paymentDate` when paid, else `dueDate` at midnight) and `effectiveValue` (`paidValue` when paid,
else `dueValue`). **Lists should show the effective pair only**; the four raw fields belong to an
edit screen.

Searching, `dateType` picks which date rules the window — and that same date is what `order` sorts by:

| `dateType` | Rows returned |
|---|---|
| `DueDate` | anything due in the window, **any status** — the bills view |
| `PaymentDate` | only `Paid` rows paid in the window — the cash view |
| `EffectiveDate` | paid rows by payment date **or** the rest by due date — the timeline view |
| `Created` / `Changed` | when the record was typed or last edited — auditing, not money |

The ids that narrow a search (`walletId`, `categoryId`, `counterpartyId`) **compose with AND**, never
union: two of them is the intersection. `0` is a value and not "unset" — it selects the rows carrying
none, so `categoryId=0` is exactly the transfer legs. To not filter by something, leave it out. An id
that does not exist matches nothing and is not an error. `limit` cuts an order; it does not page,
and there is no second page to ask for.

## Balances: exactly what counts

Three questions, three answers, **allowed to disagree** — which one is right depends on the kind of
wallet.

| Question | What it counts |
|---|---|
| **Committed** (`/api/wallets/balances`, no date) | every paid row, whatever its date. The home-screen number, correct for both kinds of wallet |
| **Cleared** (`/api/wallets/{id}/balance`) | paid rows with `paymentDate <= now`. The reconciliation view, the number to match against a bank statement |
| **Projection** (`/api/wallets/balances?atDate=D`) | paid rows before `D` plus **unpaid rows falling due between now and `D`** |

A payment marked `Paid` but dated next Friday is in the committed balance and not in the cleared one.
A past `D` gives the historical settled balance. `Reversed` rows never count anywhere, and wallets
with no rows report `0` rather than vanishing.

### Overdue is deliberately out of the projection

A row whose `dueDate` passed and was never paid is in **neither** line of the projection:

> A date that passed with no money moving is treated as an event that **did not happen and is not
> assumed to happen**. The overdue income is presumed not received; the overdue bill is presumed not
> paid, so the cash never left the wallet. The projection is pessimistic on purpose.

So: **never add overdue rows into a projected number** — you would produce a figure the app itself
will never show. Surface them as their own list beside it; they are what the person must act on.
Moving `dueDate` forward is the sanctioned way to bring one back into the forecast.

## Debit and credit card

The three balances only diverge when a wallet holds rows dated **forward**, and that is exactly what
separates the two kinds of wallet.

**Debit, checking, cash:** nothing is ever dated forward, so committed and cleared are the same
number and only the projection adds anything. No decision to make.

**Credit card:** there are three ways to put one in a ledger and two of them corrupt the reports.
Agents reach for them because they are the shortest path.

| Approach | What breaks |
|---|---|
| Log **only the invoice** as one bill | Worst. Every purchase collapses into one line: the **category is lost** and the **date is lost** — March's shopping is reported in April |
| Split the invoice by category | Recovers the categories, the **date is still wrong** |
| **Give the card its own wallet** | Correct. Each purchase keeps its own date and category, so monthly and per-category reports tell the truth |

A card is **its own wallet** and normally sits negative — the balance *is* the debt.

- **Each purchase is one transaction on the card wallet**, dated when it happened, with its real
  category, and `Paid` from the start: the money is already committed, whatever the invoice does
  later. Recording purchases as `Unpaid` is the classic mistake — the debt would vanish from the home
  screen and reappear month by month.
- **An installment purchase is N transactions**, each dated on the month it belongs to, so the later
  ones are **future-dated and already `Paid`**. That is the one legitimate source of forward-dated
  rows, and the whole reason the committed balance exists.
- The date you put on the row is the month the expense is reported in. Using the invoice's date
  re-creates, one row at a time, the defect of the two wrong approaches.
- On a card with 300 in 3 untouched installments: committed is **−300** (the debt), cleared is **0**
  (nothing charged yet), projection at +40d is −200. **Never quote the cleared balance as the card's
  balance.**
- **Card limit** is not stored and will not be — nobody could validate it and it would go stale. Given
  one, `available = limit + committed balance`.
- **Paying the invoice is an internal transfer with no category on either leg.** The expense was
  already categorised at purchase; giving the payment a category counts the same money twice and
  inflates income on the receiving side.
- **Reading one invoice**: search the card wallet over the period the invoice *covers* (its closing
  window, not its due date) by `PaymentDate` and sum. That total is what the transfer carries.

A card only reaches zero when no future installment is left. That is correct: what remains is debt
already contracted.

## Invoices: documents, not money

An invoice is the **paper**, not the payment. Registering one moves **no balance** and appears in no
report; the money is still, only and always, the transactions.

> If you register an invoice and stop, you have recorded nothing financial. Create the transactions
> too, and link them with `invoiceId`.

- **The sign is the direction, and here *you* send it**: `totalValue` negative is a document to pay,
  positive one to receive. There is no `isPayable` flag, zero is refused, and the sign is **frozen
  after creation** — a document does not change sides. If the direction was wrong, the record was.
- An invoice has **no wallet and no category**: one document may be paid from any account and its
  lines may span any number of categories.
- **The line total is computed** (`quantity * unitValue - discount`, signed by the document) — sending
  one is silently discarded, so read it back. A discount larger than the line is refused;
  `quantity: 0` is legal and means a line removed or reversed, so strike it through rather than hide it.
- **Three totals, allowed to disagree**: the header's (typed by you, never calculated), the sum of the
  lines (computed per line, never summed by the API), and the sum of the linked transactions (the only
  one that is money). Nothing reconciles them, on purpose — a document can be registered before its
  lines, and what was paid legitimately differs from what was billed.
- **N installments are N transactions** carrying the same `invoiceId`. One payment cannot settle two
  invoices; split it or leave the second unlinked.
- **No delete.** Cancelling writes only `isCancelled`: it hides the document and preserves the
  `status` it was on, which is why cancellation is a flag and not a status value.
- `status` walks `Draft → Sent → Negotiation → Active → Finalized`, with `Rejected` as the exit.
  Nothing enforces or reads the walk — it is yours to set and yours to mean.
- **Invoices are not on the change log** (asking for one is a `400`, not an empty list), and their
  `currency` is a **label**: nothing converts it, so a USD invoice settled from a BRL wallet is
  accepted and the two numbers will not agree.

## Operating recipes

**First-time setup.** Wallets with the right `baseCurrency`; categories in pairs of intent, expense
and income, including one pair for transfers; people only when the person cares about *who*.

**Seeding a wallet that already has money.** There is no opening-balance field: a wallet starts at
zero and its balance is the sum of its rows. So the first row *is* the opening balance — one paid
transaction dated the day the records begin, on a category kept for exactly that ("Opening balance",
income side, expense side when the wallet starts negative). Keep it on its own category: any other
one would turn an opening position into income the year's report then adds up.

**A bill to pay later, then settled.** Create it `Unpaid` with the real `dueDate` and `dueValue`; when
it is paid, write the real `paymentDate` and the amount that actually left — which may differ. Mind
that an update is a **full replacement**: read it, change what moved, send it all back. Fields the API
does not expose (`ReferenceCurrency`, `RC_*`) are left alone, and so is `externalIdentifier` when sent
as `null`.

**Cancelling something.** There is no delete: set `status: "Reversed"`. It stops counting in every
balance but **still appears** in `DueDate` and `EffectiveDate` searches — filter it out yourself.

**"Will I make it to the 30th?"** Projection at the end of the 30th against the projection at now;
the difference is everything falling due in between. Report the overdue list beside it, never merged.

**"What is overdue?"** `dateType=DueDate` from far past to now, keeping `Unpaid` rows. These are
exactly the rows the projection ignores.

**"How much did I spend on groceries?"** `dateType=EffectiveDate` over the window with
`categoryId`, summing `effectiveValue`; add `walletId` to narrow to one account.

**Moving money between wallets** is one transfer call, never two transactions. The source category
must be an expense and the destination must not be — or `0` on both for an internal move. You get both
legs back, cross-linked; edit the pair through the transfer, never through the transaction endpoint.

**Remembering client settings.** Preferences live beside the account, never inside the finance data:
one name per setting (`a`-`z`, `0`-`9`, `-`, up to 50 chars; value up to 512). A write replaces the
whole value of that name, so a serialized blob turns every edit into read-modify-write and two
unrelated edits clobber each other. Compose values only when a partial update would leave an
inconsistent state — a grid layout, a saved filter.

## Importing a statement

Over **REST** the import **parses and answers; it stores nothing**. If you do not create the rows that
come back, nothing happened. Importing twice, or posting the rows twice, duplicates everything.

Over **MCP it is one pipeline on the server**: `import_statement` parses the file, scans it against
what the wallet already holds and keeps the batch in memory for 20 minutes under a `stagingId`;
`commit_import` writes it, minus whatever `skipIndexes` you leave out. The file never travels twice,
and nothing is staged as a real row — a draft written and undone would fill the change log with the
import instead of with the money.

**If you can reach the file with a shell, do not base64 it into a tool call.** Upload it and commit the
handle, and the statement never enters your context at all:

```
curl -H "X-Api-Key: <key>" -F File=@extrato.ofx -F WalletId=1 \
     -F DefaultIncomeCategoryId=3 -F DefaultExpenseCategoryId=4 \
     http://host:8091/api/import/ofx/staged
→ {"stagingId":"5b7c886fdf26","parsed":42,"new":39,"stored":3,"warnings":[...],"rows":null}
→ commit_import(stagingId, skipIndexes)
```

`?includeRows=true` adds the parsed lines when you need to look at them before committing; without it
you get the counts and the warnings, which is what decides the commit.

- **Two default categories, picked by the sign the bank gave each row**, and each must sit on its own
  side of `isExpense`: a statement holds expenses *and* income, and one category for the whole file
  would flip half of it. `0`/`0` leaves rows uncategorised, which is the honest default when the
  person will classify them anyway — and then they *must* be classified, since a transaction with no
  category is refused.
- **The sign the bank gave the row is the sign that counts.** OFX signs `TRNAMT`, and the importer
  trusts it; when a row declares `DEBIT` and carries a positive amount — some banks do — the row lands
  on the income side and the import answers a **warning** instead of silently flipping it. Read
  `warnings` before committing.
- **Dedupe over REST is yours, and `externalIdentifier` is what it is for**: search the wallet over the
  statement's period, collect the ids already there, drop the imported rows that match. OFX carries
  the bank's id; MT940 does not, so there the match is date + amount + description. Over MCP the scan
  is run for you, and `find_duplicates` exposes it for rows that did not come from a file — scan with
  **the dates you are going to save**, since the comparison window comes from the rows you pass.
- Rows arrive `Paid`, with the posted date on both dates and the posted amount on both values. MT940
  descriptions come from `:86:`, the text a human reads, not from the 16-character reference on `:61:`;
  the OFX description is the payee alone, since the bank's id travels in `externalIdentifier`.
- OFX and MT940 only. CSV is deliberately absent: every bank lays its columns out differently, so the
  mapping belongs to whoever knows the file — parse it yourself and create the transactions
  (`save_transactions` writes a whole batch in one call).

## Running a finance app well

None of this is enforced. It is what a desktop client over the same library converged on after real
use — the parts that turned out to be load-bearing for someone actually running their money.

**Show the balance without being asked.** One call gives every wallet. Put it on the first screen and
refresh after every write. Nobody should have to ask for the number they came for.

**Make the projection navigable.** One curve per wallet, a short fixed past, a configurable future, a
marker on today — and a drill-down from any day into that day's rows. A chart you cannot descend from
is decoration. Let a wallet be hidden from the curve: a credit card is not part of net worth.

**"Recent" means two things**: what happened near today, and what *I* touched (`dateType=Changed`,
last day). Merge both, newest first. A December bill edited this morning belongs on today's screen.

**Keep an action queue** — unpaid rows from a few days back to the end of the month. Include the
overdue **here**, deliberately: this list is "what needs a decision", the exact opposite of the
projection. Payables and receivables live together, told apart by sign.

**Net and Balance are different numbers.** A running total seeded at zero is a *Net*; only one seeded
with the opening balance of a single wallet is a *Balance*. Label it by what it is — a Net presented
as a balance is wrong twice, and it may be mixing currencies on top.

**A yearly matrix, category × month, is half actual and half committed**: exclude transfers, exclude
reversed, exclude **overdue unpaid** (the same pessimism as the projection), include **future
unpaid**. That last inclusion is what makes the report useful in March instead of only in December.

**Recurrence is materialisation.** Let a transaction be born as several real, independent rows rather
than a rule the rest of the system has to expand. They then appear in the projection, the statement
and the yearly report for free, and June can be edited without touching May. Money that repeats
between two of the person's own wallets — a card forecast, a monthly deposit into savings — is the
same doctrine with two legs per month, and it is a series of **transfers**, never of transactions:
one wallet with a category on each side would count an expense that never left. The series identifies
itself **in the description**, so the label travels into every view with no extra column:

| Label | Intent | Why |
|---|---|---|
| `(x/Y)` | installments | the series has a known end and the **position** is the information — `(3/12)` says how much is left |
| `(Month/Year)` | a standing monthly bill | there is no meaningful position; the **period** is what matters — `Rent (Mar/2026)` |

`(3/12)` on an electricity bill tells the person nothing. Pick the label from the intent — and strip
it before comparing descriptions, because `Rent (3/12)` and `Rent (Mar/2026)` are the same bill
wearing a counter.

**Renaming a series is its own verb.** The text of a row is the one field that is fixed on its own,
without the values, the dates or the status coming along — rebuilding a row to change its name is
how a `Paid` becomes an `Unpaid` by accident. Two shapes, because one of them infers and the other
does not: a literal text per row, and a base text whose label each row recomputes **from its own due
date**. The counter form only counts correctly over the whole series, so a partial selection either
sends every row or uses the period form.

**Cloning is a separate verb** from recurrence: "another one just like this, now", not "this one and N
more ahead".

**"Show similar" — pivot off a row and drop the date window.** Same category matched by name answers
*"how has this bill behaved?"*; same counterparty answers *"what has this person cost me?"*. The whole
point is that the period is discarded: a range is how you browse, and the moment someone asks "and the
others?", the range is what stands in the way.

**Offer two settle actions, not one.** *Pay on the due date* keeps the expense in its month —
reconciling after the fact. *Pay today* moves the cash to now — actually paying. Both settle at the
agreed amount; a different one (interest, discount, partial) forces the full edit. A shortcut must
never invent a figure.

**Give bulk verbs to a selection** — amount, due day, category, settle, reverse. That is how someone
fixes a whole series whose price or date moved without opening twelve screens. Guard by meaning: only
move rows between categories of the same sign.

**Refuse to sum across currencies.** When a total spans more than one, show a dash. It is not a
failure, it is the answer: the question has no single number.

**Import flows that work**: dedupe on the bank's id, fall back to a fingerprint (wallet + date +
amount + description), dedupe *inside* the file too (overlapping statements repeat rows), and show
three piles before writing anything — matched, new, duplicate. Match before creating: an imported row
that lines up with a bill already entered should **settle** it, not become a second line. Reconcile
against the statement's closing balance, ticking row by row until the difference is zero. An import
that knows about cards turns the invoice debit into a category-less transfer, never an expense.

**Let the search remember itself** — date type, range, filters, scroll position and selection after a
refresh. Reconciling is iterative and losing your place on every refresh kills the flow.

**Inherit the context.** A transaction started from the statement arrives with that wallet and that
month; started from a filtered search, with that wallet or category. The current filter is the
current intent.

**Counterparty memory and import rules** save the monthly work: a new entry inherits category, wallet
and amount from the last one with the same counterparty, and a trigger on description or amount sets
the category and the name so the review queue does not become a chore.

**Seed the first run** with a couple of wallets and a handful of categories, expense and income, so
the first transaction does not stall on an empty dropdown.

## Traps, in one place

- Never quote the cleared balance as a credit card's debt; it reports 0 on a card whose installments
  have not been charged.
- Card purchases go in as `Paid`, dated when they happened, one row per installment.
- The card invoice payment is a transfer with **no category on either leg**.
- The projection excludes overdue rows by design. Query them separately; never fold them in.
- A running ledger total counts overdue rows and the projection does not. They disagree on purpose.
- `Reversed` rows vanish from balances but stay in searches.
- An update is a full replacement of the fields it carries, not a patch.
- An invoice is **not money**. Never tell the person a bill is recorded because the document exists.
- The invoice sign is sent by you and frozen; the invoice **line** total is computed and yours is
  discarded.
- Invoices and scenarios are absent from the change log; their `created`/`changed` are the whole trace.
- Importing stores nothing, and nothing anywhere is deduplicated.
- Creating an account is cheap and irreversible — there is no way to list or delete accounts.
- Send and expect UTC.

## Errors

| Code | Meaning |
|---|---|
| `400` | your data broke a rule. `detail` carries the library's own message — read it, it is precise |
| `401` | missing, malformed, unknown or disabled Key |
| `404` | the id does not exist, or is not a transfer when asked as one |
| `501` | a transaction type the library does not implement |

An empty history or an empty search is `200` with an empty list, never `404`.

Not available anywhere: currency conversion, statement export, CSV and CNAB import, and change
notifications. Those live in the `Simple.Finance` library, not in this service.

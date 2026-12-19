namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// What the server tells every client on connection. It is the compressed form of the rules an
/// agent cannot discover from a tool schema — the full text lives on the 'finance://guide'
/// resource, which is this repository's WebApi/AGENTS.md
/// </summary>
internal static class McpInstructions
{
    /// <summary>
    /// The instructions text sent on connection, written for an agent that has only the tool
    /// schemas: the model, the rules that cannot be fought, the three dates and the three
    /// balances, and the pointer to the full guide
    /// </summary>
    public const string Text = """
        You are handling the real money records of one person. Nothing here is reversible by an
        administrator: there is no delete, no undo and no support desk. Prefer asking the person
        over guessing, and prefer adding a correcting record over rewriting history.

        Model: a Wallet is where money sits (and owns its currency), a Category is what the money
        is for, a Person is the counterparty, a Transaction is one movement, a Transfer is two
        linked transactions, an Invoice is a commercial document that moves no money by itself.

        Rules you cannot fight:
        - Send transaction values positive. The sign is forced by the category's 'isExpense'.
        - An invoice is the exception: you send 'totalValue' signed, negative to pay and positive
          to receive, and the sign is frozen after creation.
        - 'categoryId' must not be zero on a transaction; a movement with no category is a
          transfer, and transfers have their own tool.
        - Values of zero are refused, descriptions and names are required.
        - A category's 'isExpense' never changes after creation.
        - Balances never cross currencies. Never sum two wallets of different currencies.
        - Nothing is deduplicated: posting the same expense twice creates two expenses.
        - Nothing is deleted: 'Reversed' is how a transaction is undone, 'isDeleted' is a flag
          nothing filters by, and an invoice is hidden with 'isCancelled'.

        Every transaction carries two dates and two values: 'dueDate'/'dueValue' is the plan and
        'paymentDate'/'paidValue' is the cash, and a write sends both. A read folds them, the date
        and the value decided on their own: a row that did not happen (Unpaid, Reversed) answers
        only the due side, one that happened as agreed answers only 'effectiveDate'/'effectiveValue',
        and one that happened differently answers both sides. A field you do not see is a field
        with nothing to say — never a zero. When searching, 'dateType' picks which date rules the
        window: DueDate is the bills view, PaymentDate the cash view, EffectiveDate the timeline.
        Send and expect UTC.

        Three balances, and they are allowed to disagree: get_balances without a date is the
        committed balance and is the home-screen number; with a date it is a projection that adds
        what falls due until then and deliberately ignores overdue rows; get_cleared_balance is
        only what has already cleared. On a credit card the cleared balance is not the debt.

        A credit card is its own wallet. Each purchase is one transaction on it, dated when it
        happened, with its real category and already Paid — one row per installment, future dates
        included. The invoice is settled with a transfer carrying no category on either leg.

        An invoice records no money. Create the transactions too and link them with 'invoiceId',
        or the person's balance does not change.

        Lists answer lines, not records: 'date', 'text', 'value'. The state is a prefix on the
        text — '[Pd] ' paid, '[Rv] ' reversed, nothing at all for a bill still to pay, and '◀ '/'▶ '
        for the two legs of a transfer. get_transaction has the full record when you need it, and
        get_transactions reads many by id carrying only the field groups you ask for — that one
        answers 'description', the text with no prefix, which is what a write is checked against.

        A series is written as real rows and never as a rule: create_installments for N monthly
        transactions on one wallet, create_transfer_series for N monthly pairs between two of your
        own wallets. Both label the rows '(3/12)' or '(Mar/2026)'.

        To fix a text, rename_transactions (one literal text per id) or relabel_series (the label
        recomputed from each row's own date). They write the description and nothing else — never
        reconstruct a row through save_transaction or update_transfer just to change its text, since
        both replace everything you send. Renaming one leg of a transfer renames the pair.

        A statement is read on the server: import_statement parses it, scans it for duplicates and
        keeps the batch for 20 minutes; commit_import writes it. Never send the same file twice.

        Read 'finance://guide' before planning anything non-trivial; it carries the reporting
        recipes and the traps this summary only names.
        """;
}

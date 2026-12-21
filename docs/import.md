# Importing from a previous system

A new deployment usually starts from another system's clients and catalogue. Export them as CSV (`;`, `,` or tab separated, UTF-8, header row first) and run, from `backend/src/HvacErp.Api`:

```bash
dotnet run -- import price-lists lists.csv products units.csv clients clients.csv            # dry run
dotnet run -- import price-lists lists.csv products units.csv clients clients.csv --apply    # write
```

| Kind | Matched on | Columns |
| --- | --- | --- |
| `clients` | `code` | `full_name` (required for a new client), `address`, `city`, `phone`, `mobile`, `email`, `tax_code`, `shipping_address`, `shipping_city`, `source` (a client source, created if new), `referred_by` (another client's code, in the file or already stored) |
| `price-lists` | `description` | `vat`, `markup`, `initial_discount`, `transport_fee`, `waste_disposal_fee`, `deposit_fee`, `covers_external_code`, `discount_tiers` (e.g. `10\|5` or `10+5`; replaces the list's tiers) |
| `products` | `price_list` + `brand` + `model` | `price` (required for a new unit), `category` (`Outdoor` / `Indoor`), `accessories`, `cooling_class`, `heating_class`, `cover_code`, `color`, `dimensions`, `ean`, `extra_price`, `filters`, `ref_warranty`, `stock`, `stock_notes`, `location`, `max_btu`, `max_liters`, `power`, `hydronic_price`, `is_hydronic`, `price_not_prepared`, `price_prepared`, `noise_level`, `refrigerant_gas`, `wifi`, `active` |

- **Repeatable.** A row whose key exists updates it, a new key adds one, matched case-insensitively; running the same files again reports every row *unchanged*. An empty cell keeps what is stored: the importer adds and updates, it never erases or deletes.
- **All or nothing.** Without `--apply` it only reports what it would add, update and reject, line by line. With `--apply` it writes every file in one transaction, and only when no row in any file is rejected (unknown price list or referral, duplicate key, text longer than the column, a number it cannot read…). Exit code 0 when clean, 1 with rejections, 2 for a usage error.
- **Formats.** Headers ignore case, spaces, `_` and `-` (`Full Name` = `full_name`); unknown columns are listed and ignored. Numbers take either decimal separator (`1234.50`, `1.234,50`, `1,234.50`, `€ 99`); yes/no columns take `true/false`, `yes/no`, `si/no`, `1/0` or `x`.
- **Order matters.** Files run in the order given and see each other's rows, so put `price-lists` before the `products` that name them.
- **Tenant.** Rows go to the first tenant unless `--tenant <id>` names another, as for `seed`. The import is not recorded in the audit log (a command-line run has no signed-in user); keep its report.

Open quotes and repairs are not imported yet ([roadmap §20](ROADMAP.md#20-platform-and-quality)).

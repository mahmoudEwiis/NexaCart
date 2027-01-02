# NexaCart

[![Backend](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/backend.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/backend.yml)
[![Frontend](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/frontend.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/frontend.yml)
[![End-to-end](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/e2e.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/e2e.yml)
[![Containers](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/containers.yml/badge.svg)](https://github.com/mahmoudEwiis/NexaCart/actions/workflows/containers.yml)

An online store for a single business in Egypt: a storefront for customers and a dashboard for the store's staff, in English and Arabic.

![The start page of the store, with its categories](docs/images/store.webp)

| Store management | The store in Arabic, on a phone |
|---|---|
| <img src="docs/images/dashboard.webp" alt="The dashboard, with the revenue of every day" width="560"> | <img src="docs/images/product-arabic.webp" alt="The page of a product in Arabic" width="230"> |

![The orders, with the next step of each one in its row](docs/images/orders.webp)

## Try it

The demo runs at **<https://nexacart.doasp.net>**. Sign in with one of these accounts, which all have the password `NexaDemo2027`:

| Email | Role | What to try |
|---|---|---|
| `customer@nexacart.example` | Customer | Fill the cart, order with cash on delivery, and follow the order |
| `admin@nexacart.example` | Super admin | Everything: add an employee, make a role of your own, and read what an employee did |
| `manager@nexacart.example` | Store manager | Everything, but employees only to look at, and no roles or audit log |
| `products@nexacart.example` | Product manager | Add a product, change its price, or hide it from the store |
| `orders@nexacart.example` | Order manager | Take the order of the customer from confirming it to recording its cash, without leaving the list |
| `stock@nexacart.example` | Inventory manager | Receive stock, and correct it |

Employees manage the store at [/admin](https://nexacart.doasp.net/admin). Their menus differ, because everybody only sees what their role allows. [Roles and permissions](#roles-and-permissions) has the details.

- Everybody shares these accounts, so others see what you change. Please leave them usable, and don't enter real names, addresses or phone numbers.
- The hosting is free, and stops the site when nobody visits it. The first page can take a minute.
- The store, its customers and its orders are made up. Nothing is delivered.

### Pay with a test card

Where the store offers online payment, it uses the test mode of Paymob, so no money moves. Never enter a real card. On the page of Paymob, fill in:

| Card | |
|---|---|
| Number | One of the [test cards of Paymob](https://developers.paymob.com/paymob-docs/need-help/setup-guides/test-credentials) |
| Name | `Test Account` |
| Expiry date | `01/39` |
| CVV | `123` |

| Mobile wallet | |
|---|---|
| Number | `01010101010` |
| MPIN | `123456` |
| OTP | `123456` |

To have these accounts in a store of your own, see [Demo accounts](#demo-accounts).

## What it does

**Customers** search and filter products, collect them in a cart with or without an account, use coupons, and order with cash on delivery or an online payment. They follow, cancel, repeat and return orders, print invoices, review what they received, and are told about their orders in the store and by email.

**Employees** manage the catalog, the stock, delivery prices and coupons. They confirm, ship and deliver orders, record the cash, handle returns and refunds, and decide which reviews are shown. Roles decide what each of them may do, and sensitive actions are written to an audit log. A dashboard shows how the store is doing, and so do reports, which can be compared with the days before, printed and downloaded as Excel files.

The lists do the daily work: every row has its next step and a menu with the rest, tabs say how many wait for what, and hiding a product or turning a coupon off can be undone. Each product has a timeline of everything that changed its stock.

Everything is there in English and Arabic, from left to right and from right to left.

> **Online payment** works with [Paymob](https://paymob.com), for cards and wallets in Egypt. During development, a test provider that takes no money can stand in for it.

| Part | Built with |
|---|---|
| API | .NET 10, ASP.NET Core, EF Core, ASP.NET Core Identity, FluentValidation, Serilog, Swagger |
| Database | SQL Server |
| Web | Angular 21, PrimeNG 21, SCSS |
| Tests | xUnit, Vitest, Playwright, axe |
| Running it | Docker Compose, Caddy, GitHub Actions |

## Start everything with Docker

You only need [Docker](https://docs.docker.com/get-started/get-docker/) with about 4 GB of memory for it. Copy the settings, and fill in the empty ones that the file explains:

```powershell
Copy-Item .env.example .env
```

Then start the database, the API and the web application. The first time takes a few minutes:

```powershell
docker compose up --build --detach
```

The store is at <http://localhost:8080>, and its management at <http://localhost:8080/admin>. The first employee signs in with `SUPER_ADMIN_EMAIL` and `SUPER_ADMIN_PASSWORD`.

Without an SMTP server, emails are only written to files. This copies them to a folder named `emails`:

```powershell
docker compose cp api:/data/emails emails
```

To stop, use `docker compose down`. The orders, the images and the keys behind the links in emails stay in volumes. Adding `--volumes` deletes them all.

Start it again with the same command after an update. The database gets its new migrations before the API starts.

## Publish the store

You need a server with Linux on an x64 processor (SQL Server doesn't run on ARM), 4 GB of memory and [Docker](https://docs.docker.com/engine/install/), and a domain whose DNS record points to it. Ports 80 and 443 must be open.

1. Get the code and the settings on the server:

   ```bash
   git clone https://github.com/mahmoudEwiis/NexaCart.git && cd NexaCart
   cp .env.example .env && chmod 600 .env
   ```

2. Fill in `.env`. `openssl rand -hex 32` makes a good `JWT_KEY`. Use the four lines for a domain, and the details of an SMTP server, because customers need the emails to confirm their address and to reset their password.
3. Start it with `docker compose up --build --detach`. Caddy gets the certificate for HTTPS by itself, and renews it.
4. Sign in at `/admin`, and set the delivery prices and the details of the store. Then clear `SUPER_ADMIN_PASSWORD` in `.env`, and run the command of step 3 again.

`docker compose ps` shows whether everything is running, and `docker compose logs --follow api` what the API is doing.

### Update it

Save a backup first. It is also the way back, because an older release doesn't know the newer database.

```bash
bash scripts/backup.sh
git pull
docker compose up --build --detach
```

### Back it up

`scripts/backup.sh` saves the database, the images and the keys behind the links in emails to a new folder in `backups`, while the store keeps running. It keeps the last 14. To run it every night at 3, add this line with `crontab -e`, with the folder of your copy:

```text
0 3 * * * cd /home/me/NexaCart && bash scripts/backup.sh >> backups.log 2>&1
```

Copy the folder `backups` to another place regularly: a backup on the same server is lost together with it. Backups contain the data of customers, so keep them private. The file `.env` isn't part of them, so keep a copy of it somewhere safe too.

### Bring a backup back

This replaces everything in the store with the backup, and asks before it starts. It also works on a new server, after steps 1 and 2:

```bash
bash scripts/restore.sh backups/20270101-030000
```

### On a hosting without Docker

The store also runs as one site on a Windows hosting with IIS, ASP.NET Core 10 and SQL Server. These steps are for the free plan of [MonsterASP.NET](https://www.monsterasp.net/ASP.NET-Freehosting/), which is enough to show the project: it has 256 MB of memory, no backups, and stops the site after 30 minutes without visitors.

1. On your computer, with what [development](#getting-started-for-development) needs, pack the web application and the API into `publish/nexacart.zip`. There are no keys in it.

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts/pack.ps1
   ```

2. In the control panel, create a website and an MSSQL database. Copy the **local** connection string of the database, and change `MultipleActiveResultSets=True` in it to `False`.
3. In the website, open **Scripting → Environment variables** and add:

   | Name | Value |
   |---|---|
   | `ConnectionStrings__DefaultConnection` | The connection string |
   | `Jwt__Key` | At least 32 random characters. Not those of your computer |
   | `Email__WebBaseUrl` | The address of the site with `https://`, such as `https://store.runasp.net` |
   | `SuperAdmin__Email`, `SuperAdmin__Password` | The first employee. Remove the password afterwards |
   | `Email__Smtp__Host`, `Email__Smtp__UserName`, `Email__Smtp__Password`, `Email__From` | An SMTP server, such as `smtp.gmail.com` with an app password. Without one, emails are only written to `private/emails` |
   | `Payments__Provider`, `Payments__Paymob__…` | Only for [Paymob](#paymob) |

4. In **Files**, upload the ZIP file and unzip it into `/wwwroot`, with both options on: overwrite, and restart the application pool. `web.config` has to be directly in `/wwwroot`. The first start creates the tables.
5. Ask for HTTPS in a support ticket, once the site shows the store. Nobody stays signed in before that, because the cookies only work with HTTPS. Turn on the redirect to HTTPS afterwards.

If the site answers with an error, **Logs → Event logs** says why. For a new version, make a backup of the database first, then do steps 1 and 4 again. The first start changes the database if the new version needs it, which can take a minute. Images and keys are in the folder `private`, which a new version doesn't touch.

### Demo products

This fills a store with 1000 made-up products, with pictures, sizes, prices, offers and stock, in 6 departments:

```powershell
node scripts/demo-products.mjs https://store.example.com
```

Without an address, it fills the store on this computer. It asks for the email and password of an employee, except for the store on this computer when `appsettings.Local.json` has them. It needs Node.js 24. The photos come from [Unsplash](https://unsplash.com/license), which are free to use, and are downloaded while it runs. Add `--count 50` for fewer products. If it stops, start it again, and it goes on with those that are missing. Products that were in stock can't be deleted, only archived, so try it on a store that you can empty.

### A year of demo data

[`scripts/demo-year.sql`](scripts/demo-year.sql) shows how a store with demo products looks after a year: 400 customers and 3000 orders spread over the last 12 months, with payments, refunds, returns, reviews, coupons, wishlists and stock that came and went. The dashboard and the reports have something to show right away. Add the demo products first, then run it on the database of the store:

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -C -d NexaCartDb -f 65001 -i scripts/demo-year.sql
```

On a hosting, paste the file into the query window of its database page, or run it with SQL Server Management Studio. It needs SQL Server 2017 or newer and a few seconds. If something is wrong, it changes nothing, and it refuses to run twice.

It can't be undone, so make a backup first, and don't use it in a store with real customers. It changes when the demo products were added. Governorates without a shipping price get one. The customers are made up, have no password and get no emails.

### More demo customers and reviews

Two more scripts for a store with demo products. Run them in the same way as the one above, before or after it:

- [`scripts/demo-customers.sql`](scripts/demo-customers.sql) adds 1000 customers with an address, who registered during the last year. It only runs once.
- [`scripts/demo-reviews.sql`](scripts/demo-reviews.sql) gives every demo product at least 3 reviews, in Arabic and English. It needs the customers of one of the other scripts. Run it again after adding products, and it only adds what is missing. These customers didn't buy what they write about, so don't use it in a real store.

### Demo accounts

[`scripts/demo-accounts.sql`](scripts/demo-accounts.sql) adds the accounts of [Try it](#try-it). Run it in the same way. Everybody can read their password here, so never run it in a store with real customers. One of them is super admin, so a visitor can turn off your own account. The top of the script says how to get it back, and how to leave that one out.

Run it again when a visitor changed a password: every account gets its password, name and role back.

## Getting started for development

You need:

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js 24](https://nodejs.org)
- SQL Server. The default connection is `.\SQLEXPRESS` with Windows authentication. To use another server, change `ConnectionStrings:DefaultConnection` in `backend/src/NexaCart.API/appsettings.Development.json`.

### 1. Create the database

```powershell
cd backend
dotnet tool restore
dotnet ef database update -p src/NexaCart.Infrastructure -s src/NexaCart.API
```

### 2. Fill in your keys

Keys stay on your machine, in a file that Git ignores. From `backend/src/NexaCart.API`, once:

```powershell
Copy-Item appsettings.Local.example.json appsettings.Local.json
```

Then open `appsettings.Local.json`:

| Setting | Value |
|---|---|
| `Jwt:Key` | Signs the access tokens. At least 32 random characters, such as the output of `"$(New-Guid)$(New-Guid)"` |
| `SuperAdmin` | The first employee, created when the API starts and the store has none. The password needs at least 8 characters, with a letter and a number. Remove it afterwards |
| `Payments:Provider` | `Fake` takes no money. [`Paymob`](#paymob) needs the keys of an account |

Never write keys into `appsettings.Local.example.json`, because that file is in the repository. The API only reads the local file during development. On a server, use environment variables instead, such as `Jwt__Key`.

### 3. Run the API

From `backend`:

```powershell
dotnet run --project src/NexaCart.API --launch-profile http
```

| Address | Purpose |
|---|---|
| <http://localhost:5100/swagger> | API documentation |
| <http://localhost:5100/health> | `Healthy` when the database is reachable |

### 4. Run the web application

In a second terminal, from `frontend/nexacart-web`:

```powershell
npm ci
npm start
```

| Address | Purpose |
|---|---|
| <http://localhost:4300> | Storefront |
| <http://localhost:4300/admin> | Store management |

The development server forwards `/api` to the API, so both use one address.

## Tests and builds

From `backend`:

```powershell
dotnet test --solution NexaCart.sln
dotnet build -c Release
```

The integration tests use a real SQL Server. They drop and rebuild a database named `NexaCartDb_Tests` on every run, and never touch `NexaCartDb`. To use another server, set the `NEXACART_TEST_CONNECTION` environment variable to a connection whose database name ends in `_Tests`.

From `frontend/nexacart-web`:

```powershell
npm test -- --watch=false
npm run lint
npm run format:check
npm run build
```

### Tests in a browser

From `frontend/nexacart-web`:

```powershell
npm run e2e
```

These walk through the real store in Google Chrome, which must be installed: a visitor orders with cash until the store has the money, and orders are cancelled by the customer and by the store. They also open the pages in English on a computer and in Arabic on a phone, and check them with [axe](https://github.com/dequelabs/axe-core) for accessibility problems and with the content security policy of `src/index.html` for refused content. They start the API on port 5101 and the web application on port 4301, next to the ports for development. The database `NexaCartDb_E2E` is dropped and rebuilt on every run. To use another server, set the `NEXACART_E2E_CONNECTION` environment variable to a connection whose database name ends in `_E2E`.

After a failure, `npx playwright show-trace <trace.zip>` shows every step of the test.

## Structure

```text
backend/
  src/
    NexaCart.Domain          Entities and business rules, without dependencies
    NexaCart.Application     Use cases, validation and contracts
    NexaCart.Infrastructure  Database, Identity and external services
    NexaCart.API             Endpoints, error handling and Swagger
  tests/
    NexaCart.UnitTests
    NexaCart.IntegrationTests
frontend/nexacart-web/src/app/
  core/                      API access, sign-in, translations and theme
  layouts/                   Storefront and admin layouts
  features/                  Pages, loaded when they are opened
  shared/                    Components used by several features
```

## Signing in

| Endpoint (`/api/v1/auth`) | Purpose |
|---|---|
| `POST /register` | Creates a customer account |
| `POST /login` | Returns an access token that works for 15 minutes, and sets the refresh token cookie |
| `POST /refresh-token` | Exchanges the cookie for a new access token and a new cookie |
| `POST /logout` | Ends the session on this device |
| `GET /me`, `PUT /me` | Returns the signed-in user, or changes the name, phone number and email language |
| `POST /verify-email`, `POST /resend-verification` | Confirm the email with an emailed link |
| `POST /forgot-password`, `POST /reset-password` | Choose a new password with an emailed link |
| `POST /change-password` | Changes the password and signs the other devices out |
| `GET /sessions` | Lists the devices the user is signed in on |
| `DELETE /sessions/{id}`, `DELETE /sessions/others` | Sign one device out, or all the others |

- The refresh token is in an `HttpOnly` cookie, so scripts can't read it, and only its hash is stored.
- Every refresh token works once. When an old one comes back, the session ends.
- An ended session can't be refreshed, but its last access token works until it expires.
- Reset links work once, for an hour. Verification links work for a day.
- Five wrong passwords lock the account for five minutes, and one address can send ten requests a minute that check or create credentials.

In the web application:

- The access token is kept in memory only. After a reload, and when it expires, the application gets a new one with the cookie and repeats the request.
- Signing in or out in one tab applies to the other tabs.
- Guards and the admin menu follow the user's permissions. They only decide what to show: the API checks every request.

### Addresses

`/api/v1/addresses` manages the signed-in user's own addresses, up to 20. A user with addresses has exactly one default: the first one, until another is chosen with `PUT /{id}/default`. `/api/v1/governorates` lists the 27 governorates in English and Arabic.

### Roles and permissions

| Role | Can |
|---|---|
| `SuperAdmin` | Do everything |
| `StoreManager` | Do everything, except manage employees and roles or read the audit log |
| `ProductManager` | Manage products, categories and brands |
| `OrderManager` | Handle orders and returns, and see customers |
| `InventoryManager` | Adjust the stock |
| `Customer` | Shop and manage their own account |

- A role is a set of permission keys such as `products.create`, stored in `RolePermissions`. A user can have several roles.
- Endpoints below `/api/v1/admin` ask for a permission, not a role. It is read from the database on every request, so disabling an employee works at once.
- Sensitive actions are recorded in `AuditLogs`. `GET /api/v1/admin/audit-logs` returns them.

### Emails

During development, emails are written to `backend/src/NexaCart.API/emails` as `.eml` files, which any mail program opens. To send them for real, set these in `appsettings.Local.json` or as environment variables:

| Setting | Value |
|---|---|
| `Email:From` | The sender's address |
| `Email:WebBaseUrl` | Address of the web application, for the links |
| `Email:Smtp:Host` | Mail server. Files are used when it is empty |
| `Email:Smtp:Port` | 587 by default |
| `Email:Smtp:UserName`, `Email:Smtp:Password` | Mail account |
| `Email:CheckSeconds` | How often the API looks for emails about orders, 10 by default |

## Catalog

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/categories` | The active categories as a tree |
| `GET /api/v1/brands` | The active brands |
| `GET /api/v1/products` | The products customers can buy, with search, filters and sorting |
| `GET /api/v1/products/{id}` or `/products/slug/{slug}` | One product with its variants and images |
| `GET /api/v1/products/{id}/related` | Up to 8 products from the same categories |
| `/api/v1/admin/categories` | Manage categories. Needs `categories.manage` |
| `/api/v1/admin/brands` | Manage brands. Needs `brands.manage` |
| `/api/v1/admin/products` | Manage products and their variants. Needs `products.read`, `products.create`, `products.update` or `products.delete` |
| `/api/v1/admin/product-attributes` | Manage the attributes of variants, such as Color and Size. Needs `products.read` or `products.update` |

- Categories can be four levels deep, and never form a circle. Hiding one hides everything below it.
- A category with subcategories or products can't be deleted, and neither can a brand with products.
- The slug, used in page addresses, is made from the English name when it is left out. Renaming keeps it, so old links work.
- Arabic names and descriptions are optional.
- Customers buy a variant, which has its own SKU and price. A product without choices has one variant without attributes.
- All variants of a product have the same attributes, and each combination of values appears once.
- A new product is hidden until it is published. An archived one (`isActive: false`) is kept but no longer sold.
- Saving a product needs the `version` that was read. If someone else saved it since, the answer is `409 product_changed`.

### Finding products

`GET /api/v1/products` takes these, all optional: `search`, `categoryId` (with its subcategories), `brandIds` (repeat it for several), `minPrice`, `maxPrice`, `onSale`, `sort` (`newest`, `priceAsc`, `priceDesc` or `bestSelling`), `page` and `pageSize`.

- A search needs every word somewhere in the name, description, brand or SKU, in either language. Letters that are often swapped in Arabic, such as أ and ا, count as the same.
- The price of a product in a list is that of its cheapest active variant.
- Products of a hidden brand or category stay on sale, but don't show it.

### Images

A product has up to 10 images, one of them primary. A category has one image, and a brand has a logo. Send the file as `file` in a `multipart/form-data` request:

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/admin/products/{id}/images` | Add an image |
| `PUT /api/v1/admin/products/{id}/images/{imageId}/primary` | Choose the primary image |
| `PUT /api/v1/admin/products/{id}/images/order` | Arrange the images |
| `DELETE /api/v1/admin/products/{id}/images/{imageId}` | Delete an image |
| `PUT` or `DELETE /api/v1/admin/categories/{id}/image` | Replace or remove the image of a category |
| `PUT` or `DELETE /api/v1/admin/brands/{id}/logo` | Replace or remove the logo of a brand |

- JPEG, PNG and WebP files are accepted, up to 10 MB and 25 megapixels. The content is checked, not the file name.
- Every image is drawn again and saved as WebP in two sizes, up to 1600 and 400 pixels. Hidden data, such as where a photo was taken, is not kept.
- During development the files are in `backend/src/NexaCart.API/uploads`. Elsewhere, set `Images__Directory` to a folder that survives a new release.

## Running the store

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/admin/orders` | Searches by number, name, email or phone, and filters by `status`, `paymentMethod`, `cashDue`, `refundDue`, `customerId`, `fromDate` and `toDate`. Needs `orders.read` |
| `PATCH /api/v1/admin/orders/{id}/status` | Moves an order to its next status. Needs `orders.update-status` |
| `POST /api/v1/admin/orders/{id}/cash-collection` | Records the cash of a delivered order. Needs `orders.update-status` |
| `/api/v1/admin/inventory` | The stock, and every movement of it. Needs `inventory.read`, and `inventory.adjust` to change it |
| `/api/v1/admin/coupons` | Manage coupons, and see which orders used them. Needs `coupons.manage` |
| `GET` or `PUT /api/v1/admin/shipping-rates` | The delivery price of each governorate. Needs `settings.manage` |

- An order goes from waiting to confirmed, preparing, shipped and delivered. Shipping takes the pieces out of the stock. Cancelling or refusing it gives them back.
- Changing an order needs the `version` that was read, so two employees never undo each other's work.
- `/counts` after orders, returns, customers, coupons, reviews or users returns how many there are in each tab of that list.
- A governorate without a price gets no deliveries, and 0 means free delivery. Those that a `PUT` leaves out keep their price.

## Online payments

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/payments/checkout` | Returns the page where a waiting online order can be paid |
| `GET /api/v1/payments/{id}` | Returns one of the customer's payments |
| `POST /api/v1/payments/webhooks/{provider}` | Where the provider reports what happened, with its signature |

- `Payments:Provider` names the provider: `Paymob`, or `Fake` during development. Without it, customers can only pay in cash.
- `Fake` takes no money. Its page has a button to pay and one to decline. The API refuses to start with it anywhere else.
- An online order has to be paid within the time in the store's settings, 30 minutes at first.
- Asking again while a payment is pending returns the same payment, so nobody pays twice.
- Only the provider can say that an order is paid: with a signed message, or when the API asks it, in case a message got lost. Coming back from its page proves nothing, so the page at `/checkout/payment/{orderId}` shows what the store knows, and asks again for a minute. The same message counts once.
- An order that isn't paid in time is cancelled, and others can buy what it reserved. `Payments:CheckSeconds` says how often the API looks and asks, 60 by default.
- A payment that comes later brings the order back if its stock and coupon are still there. Otherwise it is refunded, as is the payment of an order that somebody cancelled. That happens without an employee, in the same rounds.

### Paymob

These come from the [dashboard](https://accept.paymob.com/portal2/en/login) of the account. Choose **Test** at the top first: the secret key, the public key and the integration ids are others for test and live.

| In `appsettings.Local.json` | In `.env` | In the dashboard |
|---|---|---|
| `Payments:Provider` | `PAYMENT_PROVIDER` | Write `Paymob` |
| `Payments:Paymob:ApiKey` | `PAYMOB_API_KEY` | Settings → API Keys |
| `Payments:Paymob:SecretKey` | `PAYMOB_SECRET_KEY` | Settings → API Keys |
| `Payments:Paymob:PublicKey` | `PAYMOB_PUBLIC_KEY` | Settings → API Keys |
| `Payments:Paymob:HmacSecret` | `PAYMOB_HMAC_SECRET` | Settings → API Keys |
| `Payments:Paymob:IntegrationIds` | `PAYMOB_INTEGRATION_IDS` | Settings → Payment Integrations. With commas between them |

- The API refuses to start with only some of them.
- [Test cards](https://developers.paymob.com/paymob-docs/need-help/setup-guides/test-credentials) work with a test account, and no money moves.
- A store with an `https` address tells Paymob where to send its messages with every payment. Paymob can't reach a development machine, so the API asks for the result there, every 10 seconds with the settings of the example file.
- Paymob would do the same refund twice. When its answer to a refund gets lost, the API first looks how much went back. If somebody also refunded in the dashboard of Paymob, it can't tell, so the refund stays open and the log says why. Refund in the store instead.

### Returns and refunds

| Endpoint | Purpose |
|---|---|
| `POST /api/v1/returns` | Asks to return some items of a delivered order |
| `GET /api/v1/returns`, `GET /api/v1/returns/{id}` | The customer's returns |
| `POST /api/v1/returns/{id}/cancel` | Keeps the items after all |
| `/api/v1/admin/returns` | Approve, reject and receive returns. Needs `returns.manage` |
| `POST /api/v1/admin/payments/{id}/refunds` | Gives back a payment, or a part of it. Needs `payments.refund` |

- Items can be returned for some days after the delivery, 14 at first, and one return at a time. The order stays delivered.
- When the items arrive, an employee says how many can be sold again. Only those go back into the stock.
- The refund is a separate step, because not everybody who handles returns may give money away.
- All refunds of a payment together are never more than the payment. A refund that the provider doesn't answer is asked for again.
- Collected cash is a payment too. Its refund only records what an employee gave back.
- When a customer refuses the delivery of a paid order, an employee decides how much goes back. `GET /api/v1/admin/orders?refundDue=true` finds these orders, and refunds that the provider refused.

## Reviews

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/products/{id}/reviews` | The approved reviews of a product, for everybody |
| `POST /api/v1/products/{id}/reviews` | Reviews a product that the customer received |
| `GET`, `PUT` or `DELETE /api/v1/products/{id}/reviews/mine` | The customer's own review |
| `/api/v1/admin/reviews` | Approve and reject reviews, one or many at once. Needs `reviews.manage` |

- A customer has one review for each product, and only after a delivery.
- A review is in the store after an employee approves it. A changed one waits again.
- Everybody only sees the first name of the customer.
- Lists and pages of products have the average of the approved reviews. `minRating` filters by it.

## Customers

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/admin/customers` | Searches by name, email or phone, filters by `isActive`, and sorts by `newest`, `highestPaid` or `lastOrder`. Needs `customers.read` |
| `GET /api/v1/admin/customers/{id}` | The account, and what came of the orders. Needs `customers.read` |
| `PATCH /api/v1/admin/customers/{id}/status` | Activates or deactivates the account. Needs `customers.manage` |

- Deactivating needs a reason, which only employees see. It ends all sessions, and the customer can't sign in or order any more. Orders that were placed go on.
- The accounts of employees can't be deactivated here.
- `GET /api/v1/admin/orders?customerId=` returns the orders of one customer. Needs `orders.read`.

## Employees and roles

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/admin/users` | Searches by name, email or phone, and filters by `roleId` and `status` (`active`, `invited` or `deactivated`). Needs `users.read` |
| `GET /api/v1/admin/users/{id}` | The account, and what its roles allow together. Needs `users.read` |
| `POST /api/v1/admin/users` | Adds an employee and sends the invitation. Needs `users.manage` |
| `POST /api/v1/admin/users/{id}/invitation` | Sends the invitation again. Needs `users.manage` |
| `PUT /api/v1/admin/users/{id}/roles` | Replaces the roles. Needs `users.manage` |
| `PATCH /api/v1/admin/users/{id}/status` | Activates or deactivates the account. Needs `users.manage` |
| `GET /api/v1/admin/roles`, `GET /api/v1/admin/roles/{id}` | What the roles allow and how many employees have them. Needs `roles.manage` or `users.read` |
| `POST`, `PUT`, `DELETE /api/v1/admin/roles` | Adds, changes and deletes roles. Needs `roles.manage` |

- Nobody types a password for somebody else: the invitation has a link, which works for one day, to choose one.
- Nobody can change their own roles or status, or give, take or manage permissions that they don't have. Only super admins manage super admins.
- The roles that came with the store keep their names and can't be deleted. Super admins can always do everything. Other roles can be deleted when nobody has them.
- Permissions bring what they need along, such as `orders.read` for `orders.update-status`. Changes work at once.

## Dashboard

`GET /api/v1/admin/dashboard?days=30` returns the numbers of the last 7, 30 or 90 days, today included. Every employee can open it, but a part is null without its permission: `reports.sales`, `orders.read`, `customers.read`, `products.read`, `inventory.read` or `reports.products`.

- Revenue is what customers paid less what went back to them, in Egyptian pounds. A payment counts on the day it arrived, and a refund on the day it was made, whenever the order was placed. Cash counts when the store has collected it.
- Refunds that the provider refused don't count. Those without an answer yet do.
- Completed, cancelled and returned orders are those of the orders that were placed in these days.
- Best-selling products leave out cancelled, refused and unpaid online orders, and the pieces that came back.
- A day starts at midnight in Egypt.

## Reports

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/admin/reports/{type}` | A page of a report, with the totals of all pages. Sales are also compared with the days before |
| `GET /api/v1/admin/reports/{type}/excel` | The whole report as an Excel file |

The query takes `from` and `to` (at most 366 days, the last 30 without them), `language` (`en` or `ar`), `page` and `pageSize`.

| Type | What it shows | Permission |
|---|---|---|
| `sales` | The money and the new orders of every day | `reports.sales` |
| `orders` | Every order that was placed | `reports.sales` |
| `products` | What was sold and what came back | `reports.products` |
| `customers` | Who ordered, and what they paid | `reports.sales` and `customers.read` |
| `coupons` | How often each coupon was used, and its discounts | `reports.sales` |
| `inventory` | The stock as it is now | `reports.inventory` |

- The rules are those of the dashboard, so the same days give the same numbers.
- The amount of a product has the discounts and the returned pieces taken off. Delivery isn't in it.
- The value of the stock uses today's selling prices, because the store doesn't keep what it paid.
- Every download is written to the audit log.

## Notifications

| Endpoint | Purpose |
|---|---|
| `GET /api/v1/notifications` | What the customer was told, the newest first |
| `GET /api/v1/notifications/unread` | How many are unread |
| `POST /api/v1/notifications/read` | Marks one and all older ones as read |
| `POST /api/v1/notifications/orders/{id}/read` | Marks what is about one order as read |

- Every new status of an order is saved together with a notification, which is also sent by email in the customer's language.
- An email that can't be sent is tried again every five minutes, five times in all.

## API responses

Successful answers have the same shape:

```json
{ "success": true, "message": "The API is running", "data": { "name": "NexaCart API", "version": "0.1.0" } }
```

Errors follow RFC 9457 (`application/problem+json`) and add a stable `code` that the web application translates, the invalid fields in `errors`, and a `traceId` that finds the request in the log:

```json
{
  "status": 400,
  "success": false,
  "code": "validation_failed",
  "message": "Validation failed",
  "errors": [{ "field": "fullName", "code": "not_empty", "message": "'Full Name' must not be empty." }],
  "traceId": "0HNR6NKRUJIPJ:00000001"
}
```

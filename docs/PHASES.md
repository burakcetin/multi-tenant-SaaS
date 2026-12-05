# Faz Planı

Her faz sonunda solution derlenir ve çalışır durumda kalır. Parantez içi: case'deki madde.

## Yapı

```
src/
  Contracts/                  Servisler arası event sözleşmeleri (sadece record'lar)
  Expenses/
    Expenses.Domain/          Entity, enum, domain kuralları (bağımlılık yok)
    Expenses.Application/     DTO, service, validator, repository arayüzleri
    Expenses.Infrastructure/  EF Core, repository/UoW, RabbitMQ publisher, outbox, JWT
    Expenses.Api/             Controller, middleware, DI
  Notifications/
    Notifications.Api/        Consumer, bildirim kaydı, Expense HTTP client (tek proje)
tests/
  Expenses.UnitTests/
```

Bağımlılık yönü: Api → Infrastructure → Application → Domain.

## Faz 0 — İskelet ✅
- Solution, projeler, referanslar, `/health`

## Faz 1 — Domain + Persistence (TR-3, TR-6, TR-9) ✅ (migration hariç)
- `BaseEntity`: Id, TenantId, CreatedAt/By, IsDeleted, DeletedAt, DeletedBy
- Entity'ler: Tenant, User, UserRole, Expense, ExpenseApprovalHistory
- Enum'lar: Role, ExpenseCategory, Currency, ExpenseStatus
- `AppDbContext`: tek birleşik global filter (TenantId + IsDeleted), `SaveChanges` içinde TenantId atama ve soft delete çevirimi
- `(TenantId, Email)` unique partial index
- Generic `IRepository<T>` + `IUnitOfWork`
- İlk migration + seed (2 tenant, her birinde Admin / HR / Personel)

## Faz 2 — Auth + Tenant çözümleme + Kullanıcı yönetimi (TR-2, TR-4, TR-10, BR-2) ✅
- Login endpoint (`tenantCode + email + password`), JWT (sub, tenant_id, role[])
- `ICurrentUser` (TenantId, UserId, Roles) — HttpContext'ten
- Varsayılan policy: kimlik doğrulaması + tenant_id claim zorunlu
- Admin: kullanıcı listeleme, oluşturma, rol güncelleme, soft delete
- ProblemDetails exception handler, FluentValidation

## Faz 3 — Harcama iş kuralları (BR-3, BR-4, BR-6, TR-8) ✅
- Oluştur (Draft), güncelle, gönder (Draft → PendingHrApproval), sil (soft)
- Onay/red: `expense.Approve(...)`, `expense.Reject(...)` — eşik, sıralı onay, kendi talebini onaylayamama, red nedeni
- Onay kuralları DB'de, tenant bazında, Admin tarafından yönetilir (seed: 0 → HR, 5.000 → HR + Admin); kurlar TCMB today.xml'den, talebe snapshot
- Listeleme: rol bazlı görünürlük, tarih/statü/kategori filtresi, sayfalama
- FluentValidation
- Optimistic concurrency (`xmin`)

## Faz 4 — Mesajlaşma + Outbox (BR-5, TR-7, TB-1) ✅ (DLQ ve kuyruklar Faz 5'te, consumer tarafında)
- Event'ler: ExpenseCreated, ExpenseApproved, ExpenseRejected
- `OutboxMessage` aynı transaction'da yazılır, `BackgroundService` publish eder
- RabbitMQ.Client: topic exchange `expense.events`, routing key'ler, DLQ

## Faz 5 — Notification Service (BR-5, TR-1, TR-7) ✅
- Kendi schema'sı: Notification, ProcessedMessage (idempotency)
- Consumer'lar; gönderim mock (log + DB kaydı)
- Expense Service'e HTTP GET (internal endpoint + API key), Polly retry
- Bildirim listeleme endpoint'i

## Faz 6 — Çapraz konular + teslim (TB-3..6) ✅
- Correlation ID (HTTP header → mesaj header → log)
- Global exception handler (ProblemDetails)
- Swagger (JWT destekli)
- Unit testler: onay kuralları, tenant izolasyonu
- Dockerfile'lar + docker-compose (PostgreSQL, RabbitMQ, 2 API)
- README: çalıştırma, test kullanıcıları, topoloji, varsayımlar

## Faz 7 — Opsiyonel: Fiş OCR ✅
- Fiş yükleme endpoint'i (`POST /api/receipts`), talep oluştururken `receiptId`
- Python (FastAPI + Tesseract) servisi; senkron HTTP çağrısı (event yerine: kullanıcı formda sonucu bekliyor)
- Okunan toplamı forma önerme, mükerrer fiş uyarısı (Seri+Sıra / VKN+tarih+fiş no)

## Varsayımlar
- 5.000 TL eşiği, diğer para birimlerinde sabit kurla TRY karşılığı üzerinden uygulanır
- `ExpenseCreated` Draft'ta değil, gönderimde yayınlanır
- `ExpenseApproved` sadece nihai onayda yayınlanır
- Kullanıcı kendi talebini onaylayamaz; HR+Admin rolündeki tek kişi iki adımı birden geçemez
- OAuth 2.0 (TB-2) kapsam dışı

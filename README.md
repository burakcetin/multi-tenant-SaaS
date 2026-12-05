# Kurumsal Harcama Yönetim Sistemi

Multi-tenant bir e-onay platformu için harcama talebi ve onay süreci. İki bağımsız servis, tek PostgreSQL üzerinde servis başına ayrı schema ve ayrı kullanıcı, RabbitMQ üzerinden asenkron bildirimlerden oluşur.

## Topoloji

```mermaid
flowchart LR
    Client([İstemci])

    subgraph Expense Service :5001
        EA[Expenses.Api]
        OB[(OutboxMessages)]
        EDB[(PostgreSQL<br/>schema: expenses)]
        DISP[Outbox Dispatcher]
    end

    subgraph Notification Service :5002
        NA[Notifications.Api]
        CON[Consumer]
        NDB[(PostgreSQL<br/>schema: notifications)]
    end

    MQ{{RabbitMQ<br/>expense.events · topic}}
    DLQ[(notifications.expense-events.dlq)]
    TCMB[(TCMB<br/>today.xml)]
    OCR[OCR Service :5003<br/>Python + Tesseract]

    Client -->|JWT| EA
    Client -->|JWT| NA
    EA --> EDB
    EA -->|aynı transaction| OB
    OB --> DISP
    DISP -->|publish| MQ
    MQ -->|expense.*| CON
    CON -.->|işlenemeyen| DLQ
    CON --> NDB
    CON -->|GET /internal/expenses/id<br/>API key + Polly| EA
    NA --> NDB
    EA -->|kur, 30 dk cache| TCMB
    EA -->|fiş görseli → metin| OCR
    NA -.->|SignalR| Client

    OBS[Loki · Prometheus · Tempo<br/>Grafana :3000]
    EA -.->|OTLP: log, metrik, trace| OBS
    NA -.->|OTLP| OBS
```

| Servis | Sorumluluk | Schema / DB kullanıcısı |
|---|---|---|
| Expense Service | Login/JWT, kullanıcı yönetimi, harcama talepleri, onay akışı, event yayını (outbox) | `expenses` / `expenses_svc` |
| OCR Service | Fiş görselini metne çevirir (Tesseract, Türkçe); DB'si yok, alan ayrıştırma Expense Service'te | — |
| Notification Service | Event tüketimi, bildirimler, SignalR ile canlı iletim, mock email, bildirim ekranı | `notifications` / `notifications_svc` |

## Çalıştırma

Docker Desktop açıkken **`build.bat`** her şeyi build eder, ayağa kaldırır ve web arayüzünü açar. Ayrıntılar ve diğer çalıştırma yolları aşağıda.

### Migration'lar

Code-first migration'lar repoda (`Persistence/Migrations`); Development ortamında servisler açılışta `Migrate()` ile uygular, ayrıca komut gerekmez. Model değiştiğinde:

```bash
dotnet tool install -g dotnet-ef
dotnet ef migrations add <Ad> -p src/Expenses/Expenses.Infrastructure -s src/Expenses/Expenses.Api -o Persistence/Migrations
dotnet ef migrations add <Ad> -p src/Notifications/Notifications.Api -s src/Notifications/Notifications.Api -o Persistence/Migrations
```

### Visual Studio (Ctrl+F5)

`docker-compose.dcproj`'u solution'a ekle (**Add → Existing Project**), **Set as Startup Project** yap ve Docker Desktop açıkken Ctrl+F5'e bas. On container ayağa kalkar, web arayüzü (`http://localhost:5000`) açılır.

### Tamamı Docker ile

```bash
docker compose up --build
```

Seed verisi veya `docker/postgres/init.sql` değiştiyse önce veritabanını sıfırla: `docker compose down -v` (VS ile çalıştırıyorsan `docker compose -p expense-platform down -v`). `expenses-api` container'ının USD/EUR talepler için TCMB'ye (`www.tcmb.gov.tr`) çıkabilmesi gerekir.

### İzleme (Loki + Prometheus + Tempo + Grafana)

`docker compose up` ile birlikte açılır: **http://localhost:3000** (giriş istemez). Üç sinyal de Grafana'dan okunur:

| Nerede | Ne gösterir |
|---|---|
| *Dashboards → Expense Platform →* **Performans** | İstek/sn, p95, hata oranı; **neresi pahalı**: endpoint başına toplam süre, en yavaş ve en çok çağrılan endpoint'ler; giden HTTP çağrıları (OCR, TCMB, servisler arası) ve veritabanı süreleri; CPU, bellek, GC; RabbitMQ kuyruk derinliği |
| *Dashboards → Expense Platform →* **Loglar** | Seviye ve servis bazında log/hata sayısı, hata listesi, Correlation ID veya metinle arama (aynı işlemin iki servisteki logları tek listede). Log satırının detayındaki **Trace'i aç** bağlantısı o isteğin trace'ine götürür |
| *Dashboards → Expense Platform →* **Trace'ler** | **Dağıtık trace**: uçtan uca akışlar, veri değiştiren istekler ve yavaş istekler listelenir; Trace ID'ye tıklayınca zaman çizelgesi açılır. Bir isteğin iki servisteki tüm adımları tek zaman çizelgesinde. Örnek, talebin onaya gönderilmesi: `POST api/expenses/{id}/submit` → SQL komutları → `outbox publish` → RabbitMQ yayını → `process expense.created` (Notification Service) → `GET internal/expenses/{id}` (Expense Service) → SQL komutları |

İki .NET servisi log'ları Loki'ye, metrikleri Prometheus'a, trace'leri Tempo'ya OTLP ile doğrudan gönderir (`TelemetrySetup.cs`, adresler `Telemetry:*` ayarında); araya collector konmadı. Metrikler .NET'in ve Npgsql'in hazır sayaçlarıdır, elle yazılmış metrik yoktur. RabbitMQ metriklerini Prometheus kendisi çeker. OCR servisi, PostgreSQL ve RabbitMQ'nun kendi logları Loki'ye gitmez (`docker compose logs`); OCR'ın süresi Expense Service'in giden çağrı metriğinde ve trace'inde görünür. Tarayıcının CORS ön istekleri, health check'ler ve SignalR bağlantıları trace üretmez. İzleme verisi named volume'larda tutulur (`loki-data`, `prometheus-data`, `tempo-data`, `grafana-data`); container yeniden oluşturulsa da kalır, `docker compose down -v` siler. Ham sorgu için: Prometheus `http://localhost:9090`, Loki ve Tempo'ya Grafana → Explore.

### Altyapı Docker'da, servisler yerelde

```bash
docker compose up -d postgres rabbitmq ocr loki prometheus tempo grafana
dotnet run --project src/Expenses/Expenses.Api
dotnet run --project src/Notifications/Notifications.Api
```

Development ortamında servisler açılışta migration'ları uygular, Expense Service seed verisini basar.

### Adresler

| Adres | |
|---|---|
| http://localhost:5000 | **Web arayüzü**: login, şirket seçimi, talep girme, onay/red, canlı bildirimler. Admin'in başlığındaki **Metrikler** bağlantısı Grafana'yı açar |
| http://localhost:5001/swagger | Expense Service |
| http://localhost:5002/swagger | Notification Service |
| http://localhost:5003/docs | OCR Service (FastAPI) |
| http://localhost:3000/d/expense-performance | Grafana: **Performans** dashboard'u (giriş istemez) |
| http://localhost:3000/d/expense-logs | Grafana: **Loglar** dashboard'u, Correlation ID ile arama |
| http://localhost:3000/d/expense-traces | Grafana: **Trace'ler** dashboard'u, istekten bildirime uçtan uca akışlar |
| http://localhost:9090 | Prometheus: ham metrik sorgusu |
| http://localhost:15672 | RabbitMQ yönetim paneli (guest / guest) |
| http://localhost:5001/health · http://localhost:5002/health · http://localhost:5003/health | Health check'ler (Expense, Notification, OCR) |
| http://localhost:5001/.well-known/jwks.json | JWT açık anahtarı (Notification Service bununla doğrular) |

**Ağ erişimi:** yalnızca web arayüzü ve tarayıcının çağırdığı iki API (5000, 5001, 5002) ağdaki başka makinelerden erişilebilir. Veritabanı, RabbitMQ, OCR ve izleme araçlarının portları `127.0.0.1`'e bağlıdır; yalnızca bu makineden açılır (`docker-compose.yml`). Container'lar birbirine Docker ağı üzerinden ulaştığı için bu kısıt onları etkilemez.

Loki ve Tempo'nun arayüzü yoktur (`http://localhost:3100`, `http://localhost:3200`, yalnızca API); log ve trace'lere Grafana'dan bakılır. PostgreSQL: `localhost:5432`, veritabanı `expense_platform`.

Uçtan uca akış için `src/Expenses/Expenses.Api/Expenses.Api.http` ve `src/Notifications/Notifications.Api/Notifications.Api.http` dosyaları kullanılabilir.

### Web arayüzünü Docker'sız geliştirmek

```bash
cd src/Web
npm install
npm run dev        # http://localhost:5000, API'ler 5001 ve 5002'de çalışıyor olmalı
```

### Testler

```bash
dotnet test
```

xUnit + Moq; veritabanı gerektiren testler EF Core InMemory ile. Docker veya RabbitMQ gerekmez.

**CI:** `.github/workflows/ci.yml` her push ve pull request'te üç iş koşar: .NET testleri (sonuçlar `test-results` artifact'ı olarak yüklenir), web arayüzü typecheck + build, `docker compose build`.

| Proje | Kapsam |
|---|---|
| `Expenses.UnitTests` | Onay akışı (sıralı adım, kendi talebini onaylayamama, red nedeni), onay kuralı seçimi (5.000 TL sınırı), tenant izolasyonu ve soft delete, sorgulama (personel sadece kendi talepleri, tarih/statü/kategori filtresi, sayfalama), TCMB kur okuma, login ve tenant geçişi, kullanıcı ekleme, fiş okuma ve mükerrer kontrolü |
| `Notifications.UnitTests` | Event → bildirim: oluşturuldu → onaycı rol, onaylandı/reddedildi → personel; aynı event iki kez gelince tek bildirim (idempotency); Expense Service'e ulaşılamazsa detaysız bildirim; başka şirkete eklenme bildirimi ve email |

## Test kullanıcıları

Tüm şifreler: `Passw0rd!`. Login sadece email ve şifreyle yapılır; şirket sorulmaz:

```json
POST /api/auth/login
{ "email": "hr@acme.test", "password": "Passw0rd!" }
```

| Email | Acme | Globex |
|---|---|---|
| `admin@acme.test` / `admin@globex.test` | Admin | Admin |
| `hr@acme.test` / `hr@globex.test` | HR | HR |
| `yonetici@acme.test` / `yonetici@globex.test` | HR, Admin | HR, Admin |
| `personel@acme.test` / `personel@globex.test` | Personnel | Personnel |
| `personel2@test.com` (iki şirkette ayrı hesap) | Personnel | HR |

`personel2@test.com` iki şirkette ayrı hesaba sahip: login yanıtındaki `tenants` listesinde ikisi de gelir, varsayılan olarak Acme hesabıyla token verilir. `POST /api/auth/switch-tenant { "tenantCode": "globex" }` ile Globex hesabına (orada HR) geçer ve yeni token alır.

**Neden bu model?** Case "bir kullanıcı tek tenant'a aittir" ve "email tenant bazında tekil" diyor; bu korunuyor: her hesap tek tenant'a ait, aynı email iki tenant'ta iki ayrı hesap. Login email'e ait tüm hesapları bulur, şifresi tutanlar kullanıcının şirket listesi olur ve token'a `membership` claim'leri olarak yazılır (`{tenantId}:{userId}:{roller}`). Tenant değiştirme sadece bu listedeki şirketlere yapılabilir; başka bir tenant'ta aynı email'le açılmış ama şifresi doğrulanmamış bir hesaba geçilemez.

## Onay akışı

Onay adımları kodda sabit değil; her tenant'ın **onay kuralları** veritabanında tutulur ve Admin tarafından web arayüzündeki **Onay kuralları** sekmesinden (ya da `/api/approval-rules` ile) eklenir, düzenlenir, silinir. Bir kural "tutarın TRY karşılığı bu eşiği aşarsa şu roller bu sırayla onaylar" der. Seed ile her tenant'a case'teki iki kural gelir:

| Eşik (TRY, aşarsa) | Adımlar |
|---|---|
| 0 | HR |
| 5.000 | HR → Admin |

```mermaid
stateDiagram-v2
    [*] --> Draft
    Draft --> Pending: submit, kural seçilir ve talebe kopyalanır (ExpenseCreated)
    Pending --> Pending: ara adım onayı
    Pending --> Approved: son adım onayı (ExpenseApproved)
    Pending --> Rejected: herhangi bir adımda red (ExpenseRejected)
```

- Talep gönderilirken tutarın TRY karşılığı TCMB kuru ile hesaplanır, aştığı en yüksek eşikli kural seçilir ve adımları talebe kopyalanır. Kural veya kur sonradan değişse de onaydaki talepler etkilenmez.
- Her adımda sıradaki rol onaylar. Kimse kendi talebini onaylayamaz; bir adımı onaylayan kişi aynı talepte tekrar işlem yapamaz (`[HR, HR]` iki farklı HR kişisi ister).
- 0 eşikli temel kural silinemez ve eşiği değiştirilemez; aksi halde küçük tutarlar onaya gönderilemezdi.
- Red nedeni en az 10 karakterdir. Her karar adım numarası ve rolüyle `ExpenseApprovalHistory` tablosuna yazılır.
- Eşzamanlı onaylarda ikinci istek 409 alır (PostgreSQL `xmin` ile optimistic concurrency).

## Gereksinimler nerede karşılanıyor

| Gereksinim | Karşılandığı yer |
|---|---|
| BR-1, TR-2 Multi-tenant izolasyon | `TenantEntity` + EF Core named query filter (`AppDbContext`), `TenantId` JWT'den (`HttpCurrentUser`); `TenantIsolationTests` |
| BR-2, TR-4 Statik roller, rol kontrolü | `Role` enum, token'da `role` claim'leri, `[Authorize(Roles = ...)]`; birden fazla rol desteklenir |
| BR-3 Talep, durumlar, validasyon | `Expense` (Draft → Pending → Approved/Rejected), `ExpenseRequestValidator` (açıklama ≥ 20, kategori zorunlu) |
| BR-4 Onay süreci | `ApprovalRule` (seed: 0 TL → HR, 5.000 TL üzeri → HR + Admin, sıralı), red nedeni ≥ 10; `ExpenseApprovalTests`, `ApprovalRuleTests` |
| BR-5, TR-7 RabbitMQ bildirimleri | Topic exchange `expense.events`, `ExpenseCreated` / `ExpenseApproved` / `ExpenseRejected`, consumer + mock email; `ExpenseEventHandlerTests` |
| BR-6 Sorgulama | `GET /api/expenses` (tarih, statü, kategori, sayfalama); `ExpenseQueryTests` |
| TR-1 Mikroservis, servis başına DB | Expense + Notification Service, servis başına schema ve DB kullanıcısı (aşağıda) |
| TR-3 Soft delete | `IsDeleted / DeletedAt / DeletedBy`, `SaveChanges` silmeyi flag'e çevirir, global filter |
| TR-5, TR-6 Onion, Repository/UoW | `Domain` → `Application` → `Infrastructure` → `Api`; `Repository<T>`, `UnitOfWork` |
| TR-7 Senkron HTTP + Polly | Notification → `GET /internal/expenses/{id}`, `AddStandardResilienceHandler` |
| TR-8 Validasyon | FluentValidation (girdi) + domain kuralları (`DomainException`) |
| TR-9 EF Core, migrations | Code-first, `Persistence/Migrations` |
| TR-10 JWT | `POST /api/auth/login`, RS256; `sub`, `tenant_id`, `role` claim'leri |
| TB-1 Outbox | `OutboxMessages` aynı transaction'da, `OutboxDispatcher` |
| TB-2 OAuth 2.0 | Kapsam dışı (aşağıda); JWKS ile Keycloak'a geçişe hazır |
| TB-3 Unit test | `Expenses.UnitTests`, `Notifications.UnitTests` (xUnit + Moq); GitHub Actions her push'ta koşar |
| TB-4 Docker | `docker-compose.yml` |
| TB-5 Swagger | Her iki serviste JWT destekli |
| TB-6 Correlation ID | `X-Correlation-Id` header → RabbitMQ mesaj header'ı → log scope; Grafana *Loglar* dashboard'unda ID ile aranır. Ek olarak dağıtık trace (Tempo) |
| Seed data | `DbSeeder`: iki tenant, rollere göre kullanıcılar, onay kuralları |

## Mimari kararlar

**Multi-tenancy: shared schema + `TenantId`.** Case EF Core global query filter istiyor; schema-per-tenant tenant sayısı kadar migration ve model cache yönetimi gerektirirdi.
- `TenantEntity`'den türeyen her entity'ye `Tenant` ve `SoftDelete` adında iki isimli filter otomatik eklenir (EF Core 10). Login gibi tenant'ın henüz bilinmediği yerlerde sadece `Tenant` filtresi kapatılır, soft delete açık kalır.
- `SaveChanges` yeni kayıtlara `TenantId`'yi JWT'den atar; başka tenant'a ait bir kaydı yazmaya çalışmak exception fırlatır.
- Daha güçlü izolasyon gerekirse ilk adım PostgreSQL Row Level Security olurdu.

**Soft delete.** `Remove` çağrısı `SaveChanges` içinde `IsDeleted / DeletedAt / DeletedBy` güncellemesine çevrilir. `(TenantId, Email)` unique index'i `IsDeleted = false` koşullu (partial) olduğu için silinen kullanıcının email'i tekrar kullanılabilir.

**Roller.** Roller statik olduğu için enum; kullanıcıda `integer[]` sütunu olarak tutulur. Ayrı bir Role tablosu join'den başka bir şey getirmezdi.

**Outbox (TB-1).** Durum değişikliği ve event aynı `SaveChanges` ile yazılır. `OutboxDispatcher` mesajları `FOR UPDATE SKIP LOCKED` ile çeker (birden fazla instance güvenli), publisher confirm ile gönderir, 5 denemeye kadar tekrarlar. Teslim garantisi at-least-once'tır.

**Soft delete kapsamı.** Expense Service'teki tüm entity'ler (`BaseEntity`) ve `Notification` soft delete'li. Notification Service'teki `ProcessedMessages` (idempotency kaydı) ve `NotificationCursors` (son görülme zamanı) iş verisi değil, teknik kayıt; silme işlemi yok, bu yüzden soft delete alanları yok.

**Idempotent consumer.** Notification Service bildirim kaydını ve `ProcessedMessages` kaydını aynı transaction'da yazar; aynı `EventId` ikinci kez gelirse atlanır. İşlenemeyen mesajlar `requeue: false` ile DLQ'ya gider.

**İnce event'ler.** Event'ler sadece Id taşır; Notification Service detay için Expense Service'e HTTP ile sorar (TR-7). Bu çağrı:
- `X-Api-Key` ile doğrulanır. Handler, `X-Tenant-Id` header'ından sadece `tenant_id` claim'i taşıyan bir principal üretir; tenant filtresi servis çağrısında da geçerlidir.
- `AddStandardResilienceHandler` (Polly v8: retry, timeout, circuit breaker) ile korunur.
- Başarısız olursa bildirim detaysız oluşturulur; Expense Service'in kapalı olması mesajları DLQ'ya düşürmez.

**Correlation ID (TB-6).** `X-Correlation-Id` header'ı → log scope → outbox kaydı → RabbitMQ mesaj özelliği → consumer log scope → servisler arası HTTP header. Tek bir talebin iki servisteki tüm log'ları aynı id ile izlenebilir.

**İzleme ve dağıtık trace.** Log, metrik ve trace tek standartla (OpenTelemetry/OTLP) üretilir ve Loki, Prometheus, Tempo'ya doğrudan gönderilir; collector bu ölçekte fazladan bir parça olurdu, gerektiğinde araya sadece adres değiştirilerek konur. Trace'in zor kısmı outbox: istek bittikten sonra mesajı arka plandaki dispatcher yayınlar, yani isteğin trace'i o anda yoktur. Bu yüzden outbox kaydına isteğin `traceparent` değeri de yazılır (`OutboxMessages.TraceParent`); dispatcher yayını bu bağlamın altında yapar, RabbitMQ istemcisi bağlamı mesaj header'ına koyar, consumer oradan okuyup devam eder. Sonuç: istekten bildirime tek kesintisiz trace. Bir isteğe bağlı olmayan arka plan çağrıları (2 saniyede bir outbox taraması) trace üretmez (`SkipOrphanClientSpans`). Correlation ID ayrıca duruyor: istemcinin gönderebildiği ve hata mesajında görebildiği iş kimliği odur, trace ID altyapıya aittir.

**Veritabanı: tek PostgreSQL, servis başına schema.** Her servisin kendi schema'sı (`expenses`, `notifications`) ve kendi DB kullanıcısı (`expenses_svc`, `notifications_svc`) var; kullanıcılar sadece kendi schema'larına erişebiliyor (`docker/postgres/init.sql`). Servisler birbirinin tablolarını okuyamaz, iletişim sadece RabbitMQ ve HTTP üzerinden. Bu, database-per-service'in "schema-per-service" varyantı: veri sahipliği ve izolasyon korunurken tek bir PostgreSQL işletilir. Bir servis ayrı ölçeklenmek istediğinde schema'sı başka bir sunucuya taşınır; kodda sadece connection string değişir.

**JWT: RS256 + JWKS.** Token'ları sadece Expense Service imzalar (RSA özel anahtar). Açık anahtar `/.well-known/jwks.json` adresinde, OIDC discovery `/.well-known/openid-configuration` adresinde yayınlanır; Notification Service `Authority` ayarıyla anahtarı buradan alır ve token üretemez. Anahtarın `kid`'i token başlığında; anahtar değiştiğinde doğrulayan taraf JWKS'i kendiliğinden yeniden çeker. Token'ın `aud` alanı `["expenses-api", "notifications-api"]`, her servis sadece kendi adını kabul eder. Geliştirmede anahtar açılışta bellekte üretilir (restart sonrası tekrar login gerekir); production'da `Jwt:PrivateKeyPath` ile secret store'dan bağlanan bir PEM verilir:

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out jwt-private.pem
```

Keycloak'a geçişte Notification Service'te sadece `Jwt:Authority` değişir.

**Canlı bildirim (SignalR).** Notification Service bildirimi kaydettikten sonra `NotificationHub` üzerinden açık ekranlara iletir. Hub tüm rollere açık: HR/Admin rol bildirimlerini, herkes kendine özel bildirimleri alır. Bağlantı `tenant:{id}:role:{rol}` ve `tenant:{id}:user:{id}` gruplarına eklenir, bu yüzden bir tenant'ın bildirimi başka tenant'a gitmez. WebSocket header taşıyamadığı için JWT `access_token` query parametresiyle gelir (sadece `/hubs` yolunda kabul edilir). Web arayüzünde (`src/Web`) yeni bildirimde vurgu ve Web Audio ile kısa bip. Birden fazla instance'ta SignalR backplane (Redis veya Azure SignalR) gerekir.

**Web arayüzü.** Case backend odaklı; arayüz demo içindir, Swagger'a alternatif. `src/Web` altında Nuxt 4 (Vue 3, TypeScript), SSR kapalı (SPA): `nuxt generate` statik dosya üretir, nginx container'ında servis edilir; iki API'yi tarayıcıdan çağırır (CORS: `http://localhost:5000`). Sekmeler role göre: Personel "Taleplerim" (yeni talep, fiş yükleme, onaya gönder, sil); HR/Admin "Onay bekleyenler" (sıradaki adımı kendi rolünde olanlar; onayla, gerekçeyle reddet), "Tüm talepler" (durum filtresi, "Onayladıklarım") ve "Rapor" (seçilen ayda benim onayladıklarım, onaylayan bazında ve personel bazında toplamlar: `GET /api/reports/approvals`); Admin "Kullanıcılar" (ekle, rolleri düzenle, sil) ve "Onay kuralları" (eşik ve onay adımlarını ekle, düzenle, sil); herkes "Bildirimler". Şirket seçici sadece birden fazla şirket varsa görünür. Oturum `sessionStorage`'da tutulur: sayfa yenilenince login'e dönmez, sekme kapanınca silinir. 

**Kullanıcı ekleme ve bilgilendirme.** Admin bir kullanıcı eklediğinde Expense Service `UserAddedToTenant` event'ini (outbox ile) yayınlar; event roller ve aynı email'in diğer şirketlerdeki hesaplarını taşır. Kimlik email'dir: kişinin başka şirkette hesabı varsa Admin şifre girmez, yeni hesap mevcut şifreyi (hash) devralır; böylece kişi tek şifreyle girer ve login'de yeni şirket de listelenir. Notification Service o hesaplara ve yeni hesaba bildirim yazar, açık ekranlara SignalR ile iletir ve kişinin başka şirkette hesabı varsa "X şirketine şu rolle eklendiniz" emaili gönderir (`LogEmailSender`, mock). Rol değişikliğinde `UserRolesChanged` yayınlanır. Her iki durumda token'daki şirket listesi/roller eskidiği için arayüz üstte "çıkış yapıp tekrar girin" uyarısı gösterir.

**Şirketler arası veri ayrımı (web arayüzü).** Ekranda her zaman sadece seçili şirketin verisi var: bildirim listesi token'daki tenant ile filtrelenir, SignalR bağlantısı o tenant'ın gruplarına katılır ve şirket değişince ikisi de sıfırdan kurulur. Şirket seçicideki parantezli sayılar diğer şirketlerdeki okunmamış bildirim sayısıdır: `GET /api/notifications/unread-counts` sadece token'daki imzalı `membership`'ler için ve sadece sayı döner, içerik döndürmez. "Görüldü" bilgisi hesap bazında (`NotificationCursor`: tenant + kullanıcı) tutulur.

**Fiş ve OCR.** Personel yeni talep formunda fiş görseli (JPG/PNG, en fazla 5 MB) yükler: `POST /api/receipts`. Dosya türü uzantıya veya Content-Type'a değil ilk byte'lara bakılarak doğrulanır. Expense Service görseli OCR Service'e gönderir (Python + Tesseract, gri ton, küçük görseli büyütme), dönen metinden `ReceiptTextParser` tarih, toplam, Seri/Sıra, fiş no ve VKN'yi çıkarır. Okunan toplam formdaki tutara önerilir, kullanıcı düzeltebilir; talep `receiptId` ile oluşturulur. Fiş DB'de (`bytea`) tutulur; talebi görebilen herkes `GET /api/expenses/{id}/receipt` ile görür. **Mükerrer fiş:** matbu fişte Seri+Sıra, yazar kasa fişinde VKN+tarih+fiş no anahtar olur; aynı anahtarlı fiş aynı tenant'ta başka bir talepte varsa talep engellenmez, `DuplicateReceiptExpenseId` yazılır ve onaycıya uyarı gösterilir (OCR yanılabilir, son karar insanda). OCR çağrısı senkron: kullanıcı formu doldururken sonucu bekliyor, event ile asenkron yapmak formu doldurmayı geciktirirdi. OCR Service yanıt vermezse fiş yine kaydedilir, alanlar elle girilir. El yazısı alanlar (tutar, tarih) Tesseract ile okunmuyor; matbu fişte sadece basılı Seri/Sıra okunuyor. Örnek fişler web arayüzünden indirilebilir (`src/Web/public/samples`); bunlar üzerindeki gerçek OCR çıktıları `ReceiptTextParserTests`'te.

**Bilerek eklenmeyenler.** MediatR/CQRS, MassTransit (case exchange/queue/routing yapılandırmasını görmek istiyor), specification pattern, ayrı Identity servisi.

## Varsayımlar

- USD/EUR talepler için kur, talep gönderilirken TCMB günlük bülteninden (`today.xml`, döviz alış kuru) alınır ve 30 dakika cache'lenir. Kur, bülten tarihi ve TRY karşılığı talebe yazılır; onay kuralı bu TRY karşılığına göre seçilir. TCMB'ye ulaşılamazsa talep gönderimi 503 döner, eski veya uydurma bir kurla karar verilmez.
- `ExpenseCreated` taslak oluşturulurken değil, talep onaya gönderildiğinde yayınlanır.
- `ExpenseCreated` ilk adımın rolüne, ara adımda `ExpenseStepApproved` sıradaki rolün onaycılarına bildirim olarak gider. Personele "onaylandı" (`ExpenseApproved`) sadece son adımda gider.
- Talep oluşturma `Personnel` rolü ister; birden fazla rolü olan kullanıcı Personnel rolüne de sahipse talep oluşturabilir.
- Onaycıya gönderilen bildirimler rol bazlıdır: tenant'ta o roldeki herkes görür.
- Tarih filtresi talebin oluşturulma tarihi üzerindendir.

## Kapsam dışı

- **OAuth 2.0 (TB-2):** Login endpoint + RS256 JWT ile karşılandı. Keycloak'a geçişte Notification Service'te `Jwt:Authority` Keycloak'ı gösterir, Expense Service de aynı şekilde Authority'ye geçer; tenant ve rol bilgisi Keycloak'ta kullanıcı attribute'u + protocol mapper ile `tenant_id` / `role` claim'lerine taşınır. Servis kodu değişmez.
- **Notification Service'te repository katmanı:** Repository/UoW zorunluluğu Expense Service'te karşılandı; küçük servis controller ve handler'dan doğrudan `DbContext` kullanır.
- **Bildirim bazında okundu işareti:** Yok; hesap bazında "son görülme" (`NotificationCursor`) ile okunmamış sayısı var. Rol bazlı bildirimde tek tek okundu bilgisi kişi başına ayrı kayıt gerektirir.
- **Davet akışı:** Başka şirkette hesabı olan kişi davet onayı olmadan ekleniyor; gerçek sistemde kişi daveti kabul eder ve kimlik tek yerde (Identity servisi) tutulur.
- **Rapor ayı:** UTC takvim ayı; şirket saat dilimine göre ay sınırı yok.
- **Fiş depolama:** Görsel DB'de tutuluyor; gerçek sistemde object storage (S3/MinIO) + DB'de sadece anahtar. Talebe bağlanmadan bırakılan fişleri temizleyen bir iş yok.
- **El yazısı OCR:** Tesseract el yazısını okumuyor; bunun için bulut OCR (Azure Document Intelligence, Google Vision) gerekir.

## Proje yapısı

```
build.bat                     Tek komutla build + çalıştırma (docker compose up) ve adres listesi
docker-compose.yml            PostgreSQL, RabbitMQ, iki API, OCR servisi, web arayüzü (Nuxt build + nginx), Loki, Prometheus, Tempo, Grafana
docker-compose.dcproj         Visual Studio'dan Ctrl+F5 ile compose
.github/workflows/ci.yml      CI: .NET testleri, web build, docker compose build
docker/postgres/init.sql      Servis başına schema ve DB kullanıcısı
docker/prometheus/            Prometheus ayarı (OTLP alımı, RabbitMQ scrape)
docker/tempo/                 Tempo ayarı (trace'ler, OTLP alımı)
docker/grafana/               Datasource'lar ve hazır dashboard'lar (Performans, Loglar)
src/
  Contracts/                  Event sözleşmeleri, servisler arası header'lar, correlation context
  Expenses/
    Expenses.Domain/          Entity'ler, enum'lar, onay kuralları ve onay akışı (bağımlılık yok)
    Expenses.Application/     Service'ler, DTO'lar, validator'lar, repository ve kur sağlayıcı arayüzleri
    Expenses.Infrastructure/  EF Core, repository/UoW, outbox, RabbitMQ publisher, TCMB kur sağlayıcı, seed
    Expenses.Api/             Controller'lar, JWT (RS256 + JWKS), internal API key auth, middleware
  Notifications/
    Notifications.Api/        Consumer, handler, SignalR hub, mock email, bildirim DB'si,
                              Expense HTTP client
  Ocr/                        Fiş OCR servisi: FastAPI + Tesseract (main.py, tek endpoint: POST /ocr)
  Web/                        Nuxt 4 SPA: pages (login, ana ekran), components, composables (oturum, API, SignalR)
tests/
  Expenses.UnitTests/         Onay akışı ve kuralları, sorgulama, TCMB kur okuma, auth ve tenant geçişi,
                              kullanıcı ekleme, fiş okuma ve mükerrer kontrolü, service'ler (Moq), tenant izolasyonu
  Notifications.UnitTests/    Event handler: alıcı seçimi, idempotency, HTTP detay sorgusunun düşmesi
```

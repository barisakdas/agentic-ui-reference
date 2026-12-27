# Agentic UI referans implementasyonu: geliştirme planı

Durum: onaylandı ve uygulandı (2026-12-28). Bu belge uygulamadan önce yazılan plandır. Ayrıntılarda README ve kod esastır.

Plandan sonra değişenler: makaledeki üçüncü seviye (kullanıcı onaylı komut) eklendi, filtre güncelleme payload'u düz bir yamaya dönüştü ve bağlam sürümü yanıttan aksiyona taşındı.

## 1. Gereksinim analizi

Uygulama önce yapay zekâ olmadan tam çalışan bir sipariş ve ürün paneli olacak. Ajan, bu panelin zaten sahip olduğu ekranları, filtreleri ve formları kullanacak. Bir yetenek arayüzde yoksa ajanda da olmayacak.

İsterlerde açık bırakılan ya da birbiriyle çelişen noktalar ve önerdiğim yorumlar:

| Konu | Karar |
|---|---|
| 10 UI tool tanımlı, örnek registry'de 6 handler var | Her tool'un bir aksiyon tipi ve bir handler'ı olur. Tam eşleme 4.3'te. |
| "200 TL **ek** indirim" | Mevcut indirime eklenir. Yeni değeri backend hesaplar, aksiyon hem eski hem yeni değeri taşır. |
| "Getir / göster / listele" ile "bunlardan sadece" farkı | `open_*_list` filtreleri baştan kurar. `update_*_filters` mevcut filtrelerle birleştirir. |
| "Bugün" kimin saatine göre? | Yapılandırılan iş saat dilimi, varsayılan `Europe/Istanbul`. Kayıtlar UTC tutulur. |
| Conversational modda "iptal edilen siparişleri getir" | `find_order` numara dışında durum, tarih ve müşteri ölçütü de alır, en fazla 10 kayıt döner. |
| Kaydedilmemiş form varken gelen aksiyon | Çalışmaz, kullanıcıya sorulur. Ajanın hazırladığı ama kaydedilmemiş form da buna dahildir. |

İlk sürümde olmayacaklar: kimlik doğrulama, streaming, AI'ın doğrudan veri yazması, sohbetin sunucuda saklanması, feedback'in backend'e gönderilmesi. README'nin Known Limitations bölümünde yazılacaklar.

## 2. AI kütüphanesi: Microsoft.Extensions.AI

İhtiyacımız tek ajan, bir tool çağırma döngüsü ve değiştirilebilir sağlayıcı. `IChatClient`, `AIFunctionFactory` ve `FunctionInvokingChatClient` bunların hepsini karşılıyor.

| Seçenek | Sonuç |
|---|---|
| Microsoft.Extensions.AI | **Seçildi.** Microsoft'un belgesi, tool çağırma döngüsünün bu kütüphaneyle kurulabileceğini söylüyor, Agent Framework'ü çok adımlı orkestrasyon için öneriyor. |
| Microsoft Agent Framework | Oturum, iş akışı ve çoklu ajan özelliklerini burada kullanmayacağız. 1.29.0 sürümü .NET 10 projesine 11.x paketleri, tokenizer ve evaluation bağımlılıkları getiriyor. `IChatClient` üzerine kurulduğu için sonradan geçiş mümkün. |
| Semantic Kernel | Microsoft, ardılı olarak Agent Framework'ü gösteriyor. Yeni bir referans proje için uygun değil. |

Kaynaklar: [.NET + AI ecosystem](https://learn.microsoft.com/dotnet/ai/dotnet-ai-ecosystem), [AI tool calling](https://learn.microsoft.com/dotnet/ai/conceptual/calling-tools), [Agent Framework overview](https://learn.microsoft.com/agent-framework/overview/).

### Sürümler

NuGet'teki en yeni paketler 11.x. Proje .NET 10 olduğu için 10.x serisinde kalıyoruz:

| Paket | Sürüm |
|---|---|
| EF Core SQLite, AspNetCore.OpenApi, Mvc.Testing | 10.0.16 |
| Microsoft.Extensions.AI, Microsoft.Extensions.AI.OpenAI | 10.11.1 (bağımlılıkları 10.0.x'te kalıyor, 11.1.0 ise 11.0.1 çekiyor) |
| React / React Router / TanStack Query | 19.3.1 / 8.5.5 / 5.109.0 |
| Vite / TypeScript / Tailwind / Vitest | 8.4.6 / 7.1.2 / 4.3.5 / 5.1.2 |
| Zod / Zustand | 4.6.7 / 5.1.1 |

Sürümler sabitlenecek. Paketlerin birlikte derlendiğini ilk fazda sınayacağım. Lint araçları TypeScript 7 ile çalışmazsa TypeScript 6 serisine inerim.

## 3. Mimari kararlar

```mermaid
flowchart LR
  U[Kullanıcı] --> C[Chat Panel]
  C -->|mesaj + context| E["/api/assistant/chat"]
  E --> O[AssistantOrchestrator]
  O <--> L["IChatClient: OpenAI uyumlu veya Mock"]
  O --> T[Tool'lar]
  T -->|yalnızca okuma| Q[Application Queries]
  T --> A[UiActionCollector]
  A -->|mesaj + actions + trace| C
  C --> D[Action Dispatcher]
  D --> R[Registry] --> H[Handler]
  H --> S["Router / Filtre / Form taslağı"]
  S --> X[Mevcut ekran]
  X -->|mevcut REST API| W[Application Queries + Commands]
```

### Backend

1. **Katmanlar.** `Domain` iş kurallarını, `Application` sorguları ve komutları, `Infrastructure` EF Core ile AI adaptörlerini, `Api` uç noktaları içerir. `Application` projesinde AI paketi referansı bulunmaz. EF Core soyutlamalarını doğrudan kullanır, repository katmanı yazmıyoruz.
2. **AI yazamaz.** Sorgular ve komutlar ayrı sınıflardır (`OrderQueries` / `OrderCommands`). Tool sınıfları yalnızca sorguları alır. Bir mimari test, tool'ların komut sınıflarına bağımlı olmadığını denetler.
3. **Mod ayrımı sunucudadır.** Conversational modda UI tool'ları modele hiç verilmez. Prompt'a güvenmiyoruz.
4. **Tool akışı.** Tool parametreleri doğrular, kaydı veritabanında bulur, isteğe özel `UiActionCollector`'a aksiyon ekler ve modele "sıraya alındı, henüz çalışmadı" bilgisini döner. Kimlik ve sözleşme sürümünü collector verir. İstek başına en fazla 5 model turu ve 3 aksiyon.
5. **Belirsizlik.** Arama birden fazla kayıt bulursa tool aksiyon üretmez, adayları döner. Model kullanıcıya sorar.
6. **Mock sağlayıcı da bir `IChatClient`'tır.** Kural tabanlı çalışır ve gerçek function call üretir. Tool doğrulaması, collector ve trace, mock modunda da gerçek modeldekiyle aynı koddan geçer. Arayüzde "Mock AI, gerçek model değil" rozeti görünür.
7. **Zaman.** Tüm zaman hesapları `TimeProvider` üzerinden yapılır, testler saati sabitler.
8. **SQLite tipleri.** EF Core'un SQLite sağlayıcısı `DateTimeOffset` karşılaştırmasını SQL'e çeviremiyor. Bu yüzden UTC `DateTime` kullanıyoruz. `decimal` karşılaştırması destekleniyor, fiyat aralığı sorgusunu entegrasyon testiyle doğrulayacağım. API tarihleri `Z` ekiyle döndürür, gerekirse UTC dönüştürücü eklenir. `createdFrom` ve `createdTo` günlerini İstanbul gün sınırlarına sunucu çevirir.
9. **Türkçe arama.** SQLite'ın büyük-küçük harf dönüşümünün İ, ı, Ş, Ç gibi harflerde çalışmadığını varsayıyorum. Ad aramaları, kaydederken tr-TR kurallarıyla normalleştirilen ayrı bir sütunda yapılır ve testle doğrulanır.
10. **Örnek veri.** Veritabanı her açılışta sıfırlanıp yeniden doldurulur (`Database__ResetOnStartup=true`). Kalıcı veriyle "son 24 saat" senaryosu ertesi gün boş dönerdi. Gece yarısından hemen sonra açılışta da "bugün oluşturulan" kayıt bulunması ayrıca test edilir.

### Frontend

1. **Filtrelerin tek kaynağı URL'dir.** Kullanıcı filtre seçince de, ajan filtre uygulayınca da `/orders?status=cancelled&cancelledWithinHours=24` adresine gidilir. Liste ekranı isteğin kimden geldiğini bilmez. Ajanın kullanabildiği her filtrenin ekranda bir karşılığı vardır, "son 24 saatte iptal" seçeneği de buna dahildir.
2. **Ekranlar kendini bildirir.** Her ekran `usePublishScreenContext` ile ekran kimliğini, filtreleri, seçili kaydı ve veri durumunu ortak bir store'a yazar. Chat isteğindeki context buradan okunur.
3. **"Veri yüklendi" bilgisi aynı store'dan gelir.** Handler navigasyondan sonra, beklediği ekranın beklediği filtrelerle `loaded` veya `error` bildirmesini bekler. Önbellekteki eski veri yüklenmiş sayılmaz. Süre sınırı 10 saniyedir. Hedef adres zaten açıksa navigasyon olmaz, bu durumda handler listeyi yeniden yükletir.
4. **Form hazırlama bir taslakla olur.** Handler taslağı `formDraftStore`'a koyar ve düzenleme ekranını açar. Ekran kaydı yükler, taslağı forma uygular, eski ve yeni değeri gösteren bir bant çıkarır. Aynı kaydın formu zaten açıksa taslak yine uygulanır. Kaydetme yalnızca kullanıcının tıkladığı mevcut Kaydet düğmesiyle ve mevcut `PUT` ile yapılır.
5. **Chat bileşeni alan bilmez.** Sipariş ve ürün kelimeleri chat kodunda geçmez. Handler'lar `agentic-ui/handlers/` altında durur ve registry'ye kaydedilir.

## 4. Sözleşmeler

### 4.1 Chat isteği ve yanıtı

`POST /api/assistant/chat`

```json
{
  "message": "Bunlardan sadece bugün oluşturulanları göster.",
  "mode": "agentic",
  "history": [{ "role": "user", "text": "..." }, { "role": "assistant", "text": "..." }],
  "context": {
    "screenId": "orders.list",
    "filters": { "status": "cancelled", "cancelledWithinHours": 24 },
    "selectedEntity": null,
    "version": 12
  }
}
```

```json
{
  "message": "Listeyi bugün oluşturulanlarla daraltıyorum.",
  "contextVersion": 12,
  "actions": [
    {
      "id": "action-7f3a",
      "version": 1,
      "type": "orders.filters.update",
      "payload": { "set": { "createdFrom": "2026-12-28", "createdTo": "2026-12-28" }, "clear": [] }
    }
  ],
  "trace": [
    {
      "tool": "update_order_filters",
      "category": "ui",
      "arguments": { "createdFrom": "2026-12-28", "createdTo": "2026-12-28" },
      "outcome": "succeeded",
      "error": null,
      "actionId": "action-7f3a"
    }
  ]
}
```

- `history` en fazla 10 mesajdır ve yalnızca `user` ile `assistant` rolleri kabul edilir. `message` en fazla 2000 karakterdir.
- `selectedEntity` biçimi `{ "type": "order", "id": 42, "label": "ORD-1042" }`. Backend buradaki kimliğe güvenmez, kaydı yeniden bulur.
- `GET /api/assistant/info` sağlayıcı türünü ve model adını döner. Anahtar dönmez.

### 4.2 Execution result

```json
{
  "actionId": "action-7f3a",
  "status": "succeeded",
  "handler": "updateOrderFiltersHandler",
  "result": { "screenId": "orders.list", "navigated": true, "dataLoaded": true, "recordCount": 3 },
  "error": null
}
```

| `status` | Anlamı |
|---|---|
| `succeeded` | Ekran açıldı, veri yüklendi, varsa taslak forma uygulandı |
| `failed` | Handler çalıştı ama tamamlanamadı. Ekran açılıp veri gelmediyse `navigated: true, dataLoaded: false` |
| `rejected` | Bilinmeyen tip, geçersiz payload, desteklenmeyen sürüm veya eski context |
| `needs_confirmation` | Kaydedilmemiş form var, kullanıcının kararı bekleniyor |
| `skipped` | Önceki aksiyon başarısız olduğu için çalıştırılmadı |

Aksiyon varken modelin metni hemen gösterilmez. Panel önce "çalıştırılıyor" durumunu, handler bitince mesajı ve sonucu gösterir. Aksiyon başarısızsa model metninin yerine hata yazılır, sonraki isteğin geçmişine de bu metin girer.

Context sürümü yalnızca ekran, filtre veya seçili kayıt değişince artar, verinin yeniden yüklenmesi sürümü değiştirmez. Sürüm, aksiyon grubu başlarken bir kez kontrol edilir. `*.filters.update` aksiyonları mevcut ekrana bağlı olduğu için sürüm uymazsa reddedilir. Diğerleri kaydı kimliğiyle taşır, bu kontrole girmez.

### 4.3 Yetenek tablosu

| Tool | Aksiyon | Handler | Payload |
|---|---|---|---|
| `open_order_list` | `orders.list.open` | `openOrderListHandler` | sipariş filtreleri |
| `open_order_detail` | `orders.detail.open` | `openOrderDetailHandler` | `orderId, orderNumber` |
| `open_order_edit` | `orders.edit.open` | `openOrderEditHandler` | `orderId, orderNumber` |
| `update_order_filters` | `orders.filters.update` | `updateOrderFiltersHandler` | `set, clear` |
| `prepare_order_discount` | `orders.discount.prepare` | `prepareOrderDiscountHandler` | `orderId, orderNumber, currentDiscount, proposedDiscount, currency` |
| `open_product_list` | `products.list.open` | `openProductListHandler` | ürün filtreleri |
| `open_product_detail` | `products.detail.open` | `openProductDetailHandler` | `productId, name` |
| `open_product_edit` | `products.edit.open` | `openProductEditHandler` | `productId, name` |
| `update_product_filters` | `products.filters.update` | `updateProductFiltersHandler` | `set, clear` |
| `prepare_product_price_update` | `products.price.prepare` | `prepareProductPriceHandler` | `productId, name, currentPrice, proposedPrice` |

Query tool'ları (`get_order_count`, `find_order`, `find_product`, `get_product_stock`) aksiyon üretmez. Command tool kategorisi kodda tanımlı ama boş kalır.

`tests/contract/ui-actions.json` her aksiyon tipinden bir örnek içerir. Backend testi ürettiği JSON'u, frontend testi Zod şemalarını ve registry anahtarlarını bu dosyayla karşılaştırır. Taraflardan biri tek başına değişirse CI kırılır.

### 4.4 REST API

| Uç nokta | Not |
|---|---|
| `GET /api/orders` | `orderNumber, status, customerName, createdFrom, createdTo, cancelledFrom, cancelledTo, cancelledWithinHours, page, pageSize` |
| `GET /api/orders/{id}`, `PUT /api/orders/{id}` | Güncellenebilir alanlar: `customerName, status, discountAmount` |
| `GET /api/products` | `name, category, isActive, stockStatus, minPrice, maxPrice, page, pageSize` |
| `GET /api/products/{id}`, `PUT /api/products/{id}`, `GET /api/products/categories` | Güncellenebilir alanlar: `name, category, price, stockQuantity, isActive` |
| `GET /api/dashboard` | Özet sayılar |

İş kuralları `Domain` içindedir: indirim 0 ile sipariş tutarı arasında olur, teslim edilmiş veya iptal edilmiş siparişin indirimi değişmez, ürün fiyatı sıfırdan büyüktür. Hatalar `ProblemDetails` olarak döner. `prepare_*` tool'ları aynı kuralları önceden denetler, kaydetme sırasında kurallar tekrar çalışır.

## 5. Agent Inspector

Paneldeki bir düğmeyle açılır, tercih `localStorage`'da saklanır. Açıkken her asistan yanıtının altında, gönderdiğin görseldeki kart çıkar:

| Alan | Kaynak |
|---|---|
| Durum rozeti | Execution result |
| Kullanıcı talebi | Chat mesajı |
| Selected Tool, Tool Arguments | Backend `trace` |
| UI Action (tip ve JSON) | Backend `actions` |
| Frontend Handler | Registry |
| Execution Result | Dispatcher |

`trace` ile sonuç `actionId` üzerinden eşleşir. Query tool çağrıları ve reddedilen tool çağrıları da görünür. Model muhakemesi, sistem prompt'u ve anahtarlar yanıta hiç konmaz.

## 6. Güvenlik

- API anahtarı yalnızca backend'de, ortam değişkeninden okunur. `AI__Provider=openai` seçilip anahtar verilmezse uygulama açık bir hatayla durur. Sessizce mock'a düşmez.
- Aksiyonlarda URL alanı yoktur. Handler'lar rotayı kendi kurar.
- Payload'lar frontend'de katı Zod şemalarından geçer, tanımsız alan reddedilir.
- Model metni düz metin olarak basılır, HTML işlenmez.
- Müşteri ve ürün adları modele veri olarak gider. Bu metinlere gömülmüş bir talimat en fazla kayıtlı bir UI aksiyonunu tetikleyebilir, veri yazamaz.

## 7. Geliştirme fazları

Her faz derlenen ve testleri geçen bir durumda biter.

| Faz | İçerik | Bitiş ölçütü |
|---|---|---|
| 0 | Çözüm iskeleti, sabit sürümler, lint, `.gitignore`, `.env.example`, MIT lisansı | Boş backend ve frontend derlenir |
| 1 | Domain, Application, EF Core, örnek veri, REST API | API entegrasyon testleri geçer |
| 2 | Yedi ekran, filtreler, düzenleme formları, kaydedilmemiş değişiklik uyarısı | Traditional UI, AI olmadan eksiksiz kullanılır |
| 3 | Sözleşmeler, dispatcher, registry, context, handler'lar | Elle verilen aksiyon JSON'ları ekranı yönetir |
| 4 | Tool'lar, orchestrator, OpenAI uyumlu istemci, Mock, chat uç noktası | Dokuz senaryo backend testlerinde doğru tool çağrısını üretir |
| 5 | Chat paneli, mod seçimi, Inspector, onay akışı | Senaryolar tarayıcıda çalışır |
| 6 | Dockerfile'lar, Compose, GitHub Actions | `docker compose up --build` ile uygulama açılır |
| 7 | İngilizce README, Mermaid çizimleri, `docs/adding-a-capability.md` | README istenen 14 başlığı, sequence diagram'ları ve mock uyarısını içerir. Rehber yeni bir ekran örneğini baştan sona anlatır |
| 8 | Tüm kabul kriterlerinin tarayıcıda doğrulanması | 8. bölümdeki liste tamamlanır |

Compose iki container çalıştırır: API ve frontend'i sunup `/api` isteklerini yönlendiren nginx. `.env` dosyası olmadan da mock modunda açılır.

## 8. Kabul kriterleri

### Demo senaryoları (Agentic mod)

| # | Talep | Beklenen |
|---|---|---|
| 1 | Bana son 24 saat içinde iptal edilen siparişleri getir. | `orders.list.open`, `status=cancelled`, `cancelledWithinHours=24` |
| 2 | Bunlardan sadece bugün oluşturulanları göster. | `orders.filters.update`, 1. adımın filtreleri korunur |
| 3 | ORD-1042 numaralı siparişin detayını aç. | `orders.detail.open`, seçili kayıt ORD-1042 |
| 4 | Bu siparişe 200 TL ek indirim uygulamak istiyorum. | Form mevcut + 200 ile açılır, veritabanı değişmez |
| 5 | Aktif ürünleri göster. | `products.list.open`, `isActive=true`. 4. adımdaki form kaydedilmediyse önce `needs_confirmation` döner |
| 6 | Stokta bulunmayan ürünleri getir. | `products.list.open`, `stockStatus=outOfStock`, önceki filtre taşınmaz |
| 7 | Elektronik kategorisindeki ürünleri listele. | `products.list.open`, `category=Elektronik` |
| 8 | Bu ürünün fiyatını 1500 TL olarak güncellemek için formu hazırla. | Seçili ürünün formu 1500 ile açılır, seçili ürün yoksa hangi ürün olduğu sorulur |
| 9 | Son 24 saatte kaç sipariş iptal edildi? | `get_order_count`, sayı chat'te, ekran değişmez |

`needs_confirmation` durumunda chat iki seçenek gösterir: "Formda kal" ve "Değişiklikleri at ve devam et". İkincisi aynı aksiyonu yeniden çalıştırır.

Örnek veri şunları garanti eder ve testle denetlenir:

- ORD-1042 TRY cinsindendir, durumu düzenlemeye açıktır ve en az 200 TL daha indirim alabilir.
- Son 24 saatte iptal edilenler arasında hem bugün hem daha önce oluşturulmuş siparişler vardır.
- 9. senaryonun sayısı, 1. senaryonun kayıt sayısına eşittir.
- Elektronik kategorisi, stokta olmayan ürün ve pasif ürün bulunur.

### Diğer kriterler

- Belirsiz talep ("siparişi aç") aksiyon üretmez, soru döner.
- Conversational modda 1. talep sonucu chat'te listeler, ekran ve URL değişmez.
- Bilinmeyen aksiyon, geçersiz payload ve desteklenmeyen sürüm `rejected` olur.
- Kullanıcı bu arada filtreyi değiştirdiyse eski context'e bağlı filtre aksiyonu reddedilir.
- Kaydedilmemiş form varken gelen aksiyon formu silmez, onay ister.
- API kapalıyken gelen liste aksiyonu `succeeded` görünmez.
- Sınırı aşan indirim Kaydet'e basılsa da backend tarafından reddedilir.
- Panel açılınca çalışma alanı daralır, panel içeriği örtmez. Sayfa değişince sohbet kalır.
- Chat bileşeninde sipariş veya ürün modülüne import yoktur.

### Testler

| Katman | Araç | Kapsam |
|---|---|---|
| Unit | xUnit | Domain kuralları, tool parametreleri, mimari kurallar, mock ile senaryolar |
| Entegrasyon | `WebApplicationFactory` + SQLite | Sipariş ve ürün API'leri, chat uç noktası, chat sonrası verinin değişmemesi |
| Frontend | Vitest + Testing Library | Dispatcher, şemalar, filtre handler'ları, context sürümü, form taslağı |
| Sözleşme | Ortak JSON dosyası | Backend ve frontend uyumu |

Testler API anahtarı gerektirmez. Mock testleri mimariyi doğrular, gerçek bir modelin Türkçe talepleri doğru yorumladığını göstermez. Bunun için anahtar verildiğinde çalışan, CI dışında bir test grubu ekleyeceğim.

## 9. Riskler

| Risk | Önlem |
|---|---|
| Frontend araçlarının yeni ana sürümleri birbiriyle uyumsuz olabilir | Faz 0'da sınanır, gerekirse bir önceki ana sürüme inilir |
| Küçük veya yerel modeller tool seçiminde hata yapabilir | Tool açıklamaları kısa tutulur, backend doğrular, README denenen modeli yazar |
| Uzun süre açık kalan demoda "son 24 saat" verisi eskir | README yeniden başlatmayı anlatır |

## 10. Senden beklenen kararlar

| # | Soru | Önerim |
|---|---|---|
| 1 | Arayüz dili | Türkçe arayüz, İngilizce kod ve README. Demo cümleleri Türkçe. |
| 2 | Veritabanı her açılışta sıfırlansın mı? | Evet. Bedeli, yeniden başlatınca yapılan değişikliklerin silinmesi. |
| 3 | Inspector ilk açılışta görünsün mü? | Evet, kapatılabilir olsun. |
| 4 | Gerçek model denemesi hangi sağlayıcıyla yapılacak? | Anahtarı `.env` dosyasına sen ekle, sohbete yazma. Anahtar yoksa gerçek model testi yapılmamış olarak raporlanır. |

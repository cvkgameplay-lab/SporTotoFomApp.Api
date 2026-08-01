# SportotoProMax Web ve API Revizyon Promptu

Bu dokumani web/API projesini revize edecek gelistiriciye veya AI coding agent'a ver. Hedef, mevcut Spor Toto analiz motorunu SportotoProMax markasi altinda "kupon/tahmin saticisi" gibi degil, abonelikli bir veri analizi ve kapsama platformu olarak konumlandirmaktir.

## Urun Konumu

Projeyi su sekilde konumlandir:

> SportotoProMax: Spor Toto icin veri analizi, kapsama formulleri, risk dagilimi ve portfoy optimizasyonu sunan karar destek platformu.

Projeyi su sekilde konumlandirma:

- Kazandiran kupon sitesi
- Garanti tahmin servisi
- Kesin 15 veren sistem
- Bahis oynatma veya bahis sitesine yonlendirme araci
- Finansal getiri vaadi veren yatirim/oyun platformu

SportotoProMax kullaniciya bahis oynatmaz, para yatirma/cekme yaptirmaz, harici bahis sitesine yonlendirmez ve kazanc garantisi vermez. Tum metinlerde "bilgilendirme", "analiz", "karar destek", "risk", "kapsama", "gecmis performans" ve "kullanici sorumlulugu" dili kullanilmalidir.

## Marka ve Ana Deger Onerisi

Marka adi: `SportotoProMax`

Kullanim kurallari:

- Uygulama adi, navbar, hesap paneli, abonelik sayfasi ve yasal metinlerde `SportotoProMax` olarak gecmelidir.
- Alan adi veya teknik namespace gerekiyorsa `sportotopromax` kullanilabilir.
- Logo metni sade sekilde `SportotoProMax` olmali; "Pro" ve "Max" kismini abartili bahis/kazanc diliyle iliskilendirme.
- Marka sesi guvenilir, teknik, sade ve veri odakli olmali.

Kullanicinin satin aldigi sey tek tek tahmin degil, daha bilincli kupon/analiz uretme aracidir:

- Aktif Spor Toto haftasinin mac listesini ve kapanis bilgisini gosterir.
- Her mac icin 1/X/2 olasiliklarini, model guvenini ve temel aciklamalari sunar.
- Kullanicinin sectigi isaretlere gore ham kolon sayisini hesaplar.
- 13 veya 14 kapsama hedefiyle kolon listesini maliyet altinda daraltir.
- 100 kolon / 1.000 TL gibi sorumlu maliyet sinirini varsayilan davranis yapar.
- Gecmis haftalar uzerinden backtest, parametre otopsisi ve stabilite raporu sunar.
- Final portfoy icin sembol dagilimi, risk yogunlasmasi, tahmini ikramiye ve ROI metrikleri verir.

## Hukuki ve Iletisim Sinirlari

Arayuz ve pazarlama metinlerinde asagidaki kurallar uygulanmalidir:

- "Garanti kazanc", "kesin kupon", "banko para", "yatir kazan", "bugun kazanacaksin" gibi ifadeler kullanma.
- "Oyna", "bahis yap", "kuponu yatir", "su siteye aktar" gibi dogrudan islem tesvik eden CTA kullanma.
- CTA metinlerini "Analizi ac", "Kapsama olustur", "Risk dagilimini incele", "Portfoyu indir" gibi tut.
- Uygulama 18 yas alti kullanima uygunmus gibi tasarlanmamali; kayit ve abonelikte 18+ beyan kutusu eklenmeli.
- Her tahmin ve portfoy ekraninda kisa sorumluluk notu bulunmali: "Icerikler bilgilendirme ve analiz amaclidir; sonuc veya kazanc garantisi vermez."
- Harici bahis sitesi linki, reklam banner'i, affiliate linki veya para transferi entegrasyonu eklenmemeli.
- Yasal metin sayfalari SportotoProMax adiyla olusturulmali: Kullanim Sartlari, Gizlilik Politikasi, KVKK Aydinlatma, Cerez Politikasi, Platform Aciklamasi.

## Abonelik Modeli

Basit ve anlasilir 3 katman kullan:

### Free

- Guncel hafta listesi
- Temel mac bilgileri
- Sinirli yapay zeka/istatistik ozeti
- Basit ham kolon sayaci
- Haftalik 1 adet ornek analiz

### Premium

- 13 kapsama araci
- 14 kapsama araci
- 100 kolon altinda portfoy uretimi
- Model guven skoru
- Final sembol dagilimi
- Excel/TXT disa aktarma
- Haftalik premium analiz ozeti

### Pro

- Gelismis parametre ayarlari
- Gecmis hafta backtestleri
- Parametre otopsisi raporlari
- Stabil bolge ve leave-one-round-out analizleri
- Tahmini ikramiye ve ROI simulasyonu
- API erisimi
- Daha yuksek istek limiti

Ilk fiyat testi icin onerilen bant:

- Premium: 199-399 TL / ay
- Pro: 699-1499 TL / ay
- Yillik odemede 2 ay indirim

Fiyatlari kod icinde sabitleme; veritabanindan veya config/env uzerinden yonetilebilir yap.

## Sayfa ve Ekranlar

Landing page pazarlama sayfasi gibi degil, urunun kendisini gosteren aktif bir deneyim olmalidir.

Gerekli ekranlar:

- Ana Calisma Masasi
- Guncel Hafta Listesi
- Mac Analiz Detayi
- Kapsama/Formul Araci
- Portfoy Uretici
- Backtest ve Parametre Otopsisi
- Stabilite Raporlari
- Premium Planlar
- Hesap ve Abonelik
- Yasal Metinler

### Ana Calisma Masasi

Ilk ekranda sunlari goster:

- Aktif hafta/round bilgisi
- 15 maclik liste
- Her mac icin 1/X/2 olasilik cubuklari
- Model guven skoru
- Secili kolon sayisi
- Maliyet tahmini
- Kapsama modu secimi: 13 hedef, 14 hedef, dengeli portfoy
- Uret/Analiz Et butonu

### Kapsama/Formul Araci

Kullanici 15 mac icin 1/X/2 isaretlerini secebilmeli. Sistem:

- Ham kombinasyon sayisini hesaplamali
- Hedef kapsama moduna gore kolon listesini azaltmali
- Kolon sayisi ve maliyet sinirini gostermeli
- Secilen portfoyun sembol dagilimini gostermeli
- Tek sembole asiri yigilmada uyari vermeli
- Ciktiyi TXT ve Excel olarak indirebilmeli

### Parametre Otopsisi

Mevcut masaustu uygulamadaki mantik web'e tasinirken kullaniciya sade dille sun:

- Gecmis haftalarda hangi parametrelerin daha iyi calistigi
- 15/15 yakalayan veya 14+ ve pozitif ROI ureten ayarlar
- Stabil bolgeler
- Round bazli performans
- Overfit uyarilari

Burada "gecmiste iyi calisti, gelecekte garanti eder" gibi bir anlatim yapma. "Gecmis performans sinyali" ve "dayaniklilik analizi" dili kullan.

## API Tasarimi

API, web uygulamasinin ihtiyac duydugu veri ve hesaplama akisini servis etmelidir.

Onerilen endpointler:

- `GET /api/rounds/current`
- `GET /api/rounds/{roundId}/matches`
- `GET /api/rounds/{roundId}/probabilities`
- `POST /api/coverage/generate`
- `POST /api/portfolio/optimize`
- `GET /api/backtests`
- `GET /api/backtests/{roundId}`
- `POST /api/audit/parameter-search`
- `GET /api/audit/reports`
- `GET /api/audit/reports/{reportId}`
- `GET /api/subscription/me`
- `POST /api/exports/coupons`

API response'lari deterministik, sayfalanabilir ve hatalarda acik mesajli olmalidir. Uzun suren otopsi/backtest isleri background job olarak calismali; frontend polling veya server-sent events ile ilerleme gormelidir.

## Mevcut Masaustu Uygulamadan Tasinacak Yetkinlikler

Asagidaki mevcut servisleri web/API tarafinda domain mantigi olarak yeniden kullan veya uyumlu hale getir:

- `MoneyFilterService`: final kupon filtreleme, tahmini ikramiye zenginlestirme, risk ozeti
- `MonteCarloPortfolioOptimizer`: portfoy secimi, sembol dagilimi, cesitlilik
- `OptimizationOptions`: maliyet ve optimizasyon parametreleri
- `CounterfactualParameterSearchService`: geriye donuk parametre arama
- `ParameterAuditReportService`: parametre otopsisi raporu
- `ParameterStabilityAnalysisService`: stabilite analizi, heatmap/csv raporlari
- `PredictionRepository`: run, sonuc, model bilgisi, learned strategy ve audit verisi
- `SporTotoClient`: resmi/guncel mac ve tahmini ikramiye verisi cekme

Servisleri dogrudan UI'ya baglama. Domain servisleri API katmanindan cagrilsin, frontend yalnizca API ile konussun.

## Veri Modeli

Gerekli temel tablolar veya var olan tablolara karsilik gelen kaynaklar:

- Users
- Subscriptions
- Rounds
- Matches
- MatchProbabilities
- PredictionRuns
- PredictionRunResults
- PredictionRunModelInfo
- PredictionRunMatchMatrix
- LearnedPredictionStrategies
- CounterfactualParameterAttempts
- AuditReports
- CouponExports

Abonelik yetkileri feature flag gibi kontrol edilmeli:

- `canUseCoverage13`
- `canUseCoverage14`
- `canExport`
- `canRunBacktest`
- `canViewAuditReports`
- `canUseApi`

## Tasarim Yonu

Urun operasyonel bir analiz araci gibi hissettirmeli:

- Abartili bahis sitesi estetigi kullanma.
- Koyu neon, agresif kazanc dili ve "casino" hissi verme.
- Sakin, guvenilir, veri odakli arayuz kur.
- Tablolar, filtreler, segmented controls, grafikler ve kompakt paneller kullan.
- Mobilde 15 mac secimi hizli ve hatasiz olmali.
- Grafiklerde ROI, isabet, kolon sayisi ve risk yogunlasmasi kolay okunmali.

Ana renk paleti tek bir renge yaslanmasin. Yesil sadece basari/pozitif ROI icin, kirmizi sadece risk/negatif ROI icin kullanilsin.

## Kritik UX Metinleri

Kullanilabilecek CTA ornekleri:

- Analizi ac
- Kapsama olustur
- Portfoyu optimize et
- Risk dagilimini incele
- Raporu indir
- Premium ozeti gor

Kullanilmamasi gereken CTA ornekleri:

- Hemen oyna
- Kuponu yatir
- Kesin kazan
- Banko kupon al
- Garantili tahminleri gor

Kisa sorumluluk notu:

> SportotoProMax yalnizca veri analizi ve karar destek amaciyla bilgi sunar. Sonuc veya kazanc garantisi vermez; nihai karar ve sorumluluk kullaniciya aittir.

## Basari Metrikleri

Revizyon sonunda urunun basarisi su metriklerle takip edilsin:

- Free -> Premium donusum orani
- Premium 4 hafta elde tutma orani
- Haftalik aktif kullanici
- Kapsama araci kullanim sayisi
- Export edilen portfoy sayisi
- Parametre otopsisi raporu goruntuleme sayisi
- Abonelik iptal nedenleri
- Destek/itiraz/sonuc sikayeti orani

## Kabul Kriterleri

Revizyon tamamlandiginda:

- Kullanici ilk ekranda aktif haftayi ve analiz aracini gorebilmeli.
- Kullanici 15 mac icin isaret secip kolon/kapsama uretebilmeli.
- Sistem 100 kolon maliyet sinirini varsayilan olarak uygulamali.
- Premium kilitli ozellikler net ama rahatsiz etmeyen sekilde ayrilmali.
- Kazanc garantisi veya bahis oynatma izlenimi veren metin kalmamali.
- Yasal metin sayfalari ve sorumluluk notlari hazir olmali.
- API endpointleri auth ve abonelik yetkisine gore korunmali.
- Uzun sureli audit/backtest islemleri background job olarak calismali.
- Export edilen kuponlar sade TXT ve Excel formatinda alinabilmeli.

## Uygulama Talimati

Web/API projesini revize ederken once mevcut mimariyi oku, sonra asagidaki sirayla ilerle:

1. Mevcut web/API proje yapisini ve auth/abonelik altyapisini tespit et.
2. Domain servislerini API katmanina tasimak icin en dusuk riskli entegrasyon yolunu belirle.
3. Ana Calisma Masasi ve Kapsama/Formul Araci ekranlarini onceliklendir.
4. Premium/Pro yetkilendirme kontrollerini ekle.
5. Parametre otopsisi ve stabilite raporlarini ikinci faz olarak bagla.
6. Tum pazarlama ve UI metinlerini analiz/karar destek konumuna gore temizle.
7. Build, lint ve temel akislari test et.

Sonuc olarak kullanicinin eline "tahmin satan" degil, "SportotoProMax markasi altinda Spor Toto analiz ve kapsama ureten abonelikli SaaS" gecmelidir.

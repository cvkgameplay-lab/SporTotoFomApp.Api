# SportotoProMax API Faz 2 Plani

Bu faz ilk revizyonda bilincli olarak acilmayan uzun sureli analiz islerini kapsar.

## Kapsam

- `GET /api/backtests`
- `GET /api/backtests/{roundId}`
- `POST /api/audit/parameter-search`
- `GET /api/audit/reports`
- `GET /api/audit/reports/{reportId}`
- Stability raporlari ve heatmap/csv ciktisi

## Uygulama Notlari

- Backtest, parameter-search ve stability isleri request thread'i icinde calismamali.
- Uzun sureli isler background job olarak kuyruklanmali.
- Frontend polling icin job id, status, progress, warnings ve result url alanlari standartlastirilmali.
- Pro abonelik kapisi uygulanmali: `canRunBacktest`, `canViewAuditReports`, `canUseApi`.
- Tum response metinleri analiz, karar destek, risk ve gecmis performans dili kullanmali.
- Sonuc veya kazanc garantisi veren, bahis oynatmaya yonelten veya harici bahis sitesine yonlendiren metin uretilmemeli.

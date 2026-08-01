# Autopsy API Endpoints

All autopsy endpoints apply a default `maxColumnCount=100` limit, which means the default playable cost cap is `100 * 10 = 1000 TL`.

Supported sources:

- `LearnedPredictionStrategies`
- `CounterfactualParameterAttempts`
- `PredictionRuns` / `PredictionRunResults`
- `HistoricalResults` / `HistoricalResultPayouts`

Endpoints:

- `GET /api/autopsy/rounds`
- `GET /api/autopsy/summary`
- `GET /api/autopsy/rounds/{roundId}`
- `GET /api/autopsy/chart-data?roundId=&minCorrect=14&positiveRoiOnly=true&exactOnly=false&maxColumnCount=100`
- `GET /api/autopsy/stability`
- `GET /api/autopsy/seed-neighborhoods`
- `GET /api/autopsy/leave-one-round-out`
- `GET /api/experiment/recommended-strategies?limit=20&maxColumnCount=100`

`/api/autopsy/chart-data` returns scatter points with `sourceRunId` and `resultPattern`, plus heatmap cells grouped for chart rendering.

`/api/experiment/recommended-strategies` returns autopsy-first seeds before default/grid strategies. Parameter precision is preserved with high-precision numeric DTO fields, including `thirdSelectionThreshold`, `uniformBlend`, `patternScoreWeight`, Hamming settings, i15 bounds, and pattern weights. Returned `sourceRoundId` / `sourceRunId` show which autopsy seed produced the recommendation.

Large autopsy queries use fallback plans. Exact, 14+, and positive ROI rows are prioritized; low-performing attempt rows are loaded with deterministic sampling when needed. Responses include `warnings` when a lighter plan or degraded result is used.

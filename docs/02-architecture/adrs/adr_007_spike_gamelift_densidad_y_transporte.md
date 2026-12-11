# ADR-007: Spike Amazon GameLift — Transporte WebSocket Nativo y Densidad Multi-Mesa (`.NET 9`)

| Campo | Definición |
| :--- | :--- |
| **Estado** | Aceptado — Cierre Sprint 1 |
| **Fecha** | `2026-12-11` |
| **Autor** | Angel Luis Rosario (ALR COMPANY) |
| **ADRs Relacionados** | `ADR-001` (AWS + Amazon GameLift Managed Containers), `ADR-002` (`.NET 9`), `ADR-004` (Flutter Zero-Trust) |

---

## 1. Contexto y Decisión (Qué cambia)

Se formaliza la arquitectura de tiempo real validada en el **Spike del Sprint 1** entre `WebApi.Gateway`, `GameServer.Host` y el cliente Flutter *Zero-Trust*:

1. **Transporte en tiempo real:** **WebSocket nativo sobre Kestrel (`.NET 9`, TLS en borde/flota)** en la ruta `/ws/game` serializando contratos congelados `Core.Contracts.V1` en **UTF-8 JSON `camelCase`**, descartando `SignalR` para el canal autoritativo de mesa.
2. **Autenticación de sesión (*Zero-Trust*):** `WebApi.Gateway` emite tickets efímeros (`TTL = 2 min`) en `POST /api/v1/gamelift/sessions` firmados con `HMAC-SHA256` (`psess1.<payload>.<mac>`, verificación en tiempo constante). `GameServer.Host` valida firma, expiración y **uso único anti-replay** (`SpikeTableRegistry`) antes del `101 Switching Protocols`.
3. **Densidad objetivo por contenedor:** **150 a 250 mesas concurrentes** por contenedor `.NET 9` (`1 vCPU / 2048 MiB` en `awscc_gamelift_container_group_definition`, instancias `c6i.large`).

---

## 2. Justificación Técnica (Por qué se diseñó así)

### Evidencia Empírica del Benchmark (`SpikeConcurrentLoadBenchmarkTests`)
Ejecución sobre socket TCP real de Kestrel con **20 clientes `ClientWebSocket` concurrentes**, **500 tramas** (`25` `SpikePingCommand` → `SpikePongEvent` por cliente) y **155 mesas activas en proceso**:

| Métrica | Valor Medido | Umbral Sprint 1 | Estado |
| :--- | :---: | :---: | :---: |
| **Latencia `p50` (RTT)** | **`4.93 ms`** | — | Óptimo |
| **Latencia `p95` (RTT)** | **`13.10 ms`** | `< 100 ms` | **APROBADO (`7.6x` margen)** |
| **Latencia `p99` / `max`** | `45.82 ms` / `46.22 ms` | `< 100 ms` | Aprobado |
| **Memoria Gestionada (`GC`)** | **`5.46 MB`** | `<= 2048 MiB` | Margen amplio para `150–250` mesas |

- **WebSocket nativo vs. SignalR:** El cliente multi-plataforma está construido en **Flutter** (`v1_contracts.dart`). WebSocket nativo con `ArrayPool<byte>` y `System.Text.Json` evita dependencias de clientes SignalR de terceros en Dart, elimina *overhead* de negociación/framing propietario y reduce asignaciones por mensaje.
- **Empaquetamiento multi-mesa:** Con `5.46 MB` de heap base y estado en memoria de mesa de póker estimado en `< 32 KB` por mesa (9 asientos + mazo + botes + timers), alojar `150–250` mesas en un solo contenedor `.NET 9` mantiene consumo `< 250 MB` y maximiza la eficiencia económica en Amazon GameLift Managed Containers.

---

## 3. Consecuencias, Límites y Riesgos Operativos

- **Protección DoS de trama (`DELTA`):** `SpikeWebSocketHandler` impone un límite duro de **`4,096` bytes** por trama entrante (`WebSocketCloseStatus.MessageTooBig`) y rechaza tramas fragmentadas o no textuales.
- **Compatibilidad Web y Móvil:** El handshake acepta el ticket tanto por header `X-Player-Session-Id` (iOS/Android/Desktop) como por query parameter `playerSessionId` (Flutter Web, donde la API W3C `WebSocket` restringe headers personalizados), prohibiendo loggear query strings con credenciales.
- **Evolución en Sprint 2/3:** Al integrar el SDK nativo de servidor de Amazon GameLift en contenedores productivos, `IGameSessionTicketVerifier` delegará la aceptación final de sesión junto con la máquina de estados autoritativa de Texas Hold'em y *checkpoints* en `hand_histories`.

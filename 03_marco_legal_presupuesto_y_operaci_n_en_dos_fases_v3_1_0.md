# Marco Legal, Presupuesto y Operación en Dos Fases
## Plan Regulatorio, Financiero y de Transición — Plataforma Competitiva (Módulo Póker)

| Campo | Especificación Cerrada |
| :--- | :--- |
| **Versión** | `3.1.0` (Sincronizada con equipo nominal: Angel, Cristian, Ray y Josué) |
| **Documentos vinculados** | `01_gobernanza_ingenieria_alr_poker.md` · `02_plan_maestro_arquitectura_sprints_v2.md` |
| **Modelo de lanzamiento** | **Fase 1 (Meses 1–18):** Economía Social/VIP + *Freerolls* Promocionales ($\text{Licencia de juego} = \text{USD } 0$) |
| **Modelo de expansión** | **Fase 2 (Activación por Gatillos):** Dinero Real Licenciado (Curazao LOK / Isla de Man GSC / Malta MGA) |
| **Aviso legal** | Marco operativo y financiero de ingeniería de producto; la constitución societaria, *Legal Opinion* vinculante, bases promocionales y solicitud de licencia deben ser ejecutadas y firmadas por firma legal especializada en *iGaming* y derecho promocional. |

---

## 1. Estrategia Ejecutiva Aprobada: Dos Fases sobre Una Sola Arquitectura

Lanzar dinero real el Día 1 bloquea la salida al mercado durante 4–8 meses (licencia + banca + PSP *High-Risk*) y quema capital fijo con mesas sin liquidez. El proyecto ejecuta la operación en dos fases sobre el mismo código base:

1. **Fase 1 (Meses 1 a 18 — Operación Comercial Inmediata sin Licencia de Casino):**
   * Monetización vía **Carril A** (fichas sociales `PLAY_CHIPS`, cosméticos y suscripción VIP en Apple IAP, Google Play Billing y Stripe).
   * Adquisición y retención vía **Carril B** (torneos gratuitos *Freerolls* con premios en efectivo/tarjetas regalo financiados por presupuesto de marketing o patrocinadores).
   * **Objetivo:** Validar liquidez Peer-to-Peer (P2P), retención, antifraude e ingresos manteniendo un historial regulatorio (*Fit & Proper*) $100\%$ limpio.
2. **Fase 2 (Activación Condicionada — Dinero Real Licenciado):**
   * Se inicia el trámite de licencia únicamente al cumplirse los **3 Gatillos Cuantitativos** (Sección 5.2).
   * Aprobada la licencia y certificado `ISecureRng`, Ray conecta el PSP *High-Risk* sobre `IPaymentGateway` y Angel activa `REAL_TOKENS` país por país vía *Feature Flags*.

---

## 2. Cortafuegos Legal Obligatorio de Fase 1

El juego regulado se configura cuando coexisten simultáneamente tres elementos:

$$\text{Pago / Contraprestación} + \text{Azar (Póker)} + \text{Premio en Efectivo} = \text{Apuesta Regulada}$$

En Fase 1 se elimina **por diseño de software y por contrato legal** el elemento de Pago en toda competencia que otorgue premio real, manteniendo dos carriles incomunicados:

| Dimensión | Carril A: Economía Social y VIP (`PLAY_CHIPS`) | Carril B: Torneos Gratuitos (`PROMO_PRIZE_USD`) |
| :--- | :--- | :--- |
| **Qué adquiere/hace el usuario** | Compra `PLAY_CHIPS`, avatares, cosméticos, estadísticas avanzadas o membresía VIP. | Compite en *Freerolls* programados con inscripción $100\%$ gratuita (*No Purchase Necessary*). |
| **Dirección del dinero** | **Solo entrada** (Apple IAP, Google Play Billing, Stripe Web). **Cero salidas.** | **Solo salida controlada** desde presupuesto topado (`MarketingPrizePool`) o patrocinadores. |
| **Regla inmutable en BD y Dominio** | Valor monetario $= \text{USD } 0$. Intransferibles entre usuarios y jamás canjeables por efectivo ni usables para entrar a torneos con premio. | Igualdad absoluta de fichas iniciales y reglas para todos los participantes elegibles (sean VIP o gratuitos). |

### Líneas Rojas Absolutas (Prohibido en Fase 1 — Cero Excepciones)
1. **Prohibido** crear *freerolls* con premio exclusivos para usuarios VIP o compradores de fichas.
2. **Prohibido** vender *rebuys*, *add-ons*, fichas extra o boletos para competencias con premio real.
3. **Prohibido** habilitar transferencias P2P de `PLAY_CHIPS` entre jugadores.
4. **Prohibido** aceptar apuestas con dinero real bajo la empresa o los socios (UBOs) antes de tener licencia vigente (destruye elegibilidad *Fit & Proper* para Fase 2).

---

## 3. Reglas AML, KYC, Dispersión de Premios y Cumplimiento de Tiendas (Fase 1)

### 3.1 Protocolo Obligatorio de Pago a Ganadores (`IPayoutProvider` — Propiedad: Ray + Angel)
Ningún premio se paga a cuentas de terceros ni al instante al terminar el torneo. Todo premio cumple estas 4 reglas no negociables:

1. **Elegibilidad previa al torneo (Angel):** Mayoría de edad (18+), país permitido en Cloudflare *geo-fencing* y verificación telefónica **SMS/OTP** activa.
2. **Retardo Antifraude Obligatorio 24–48 horas (Angel + Ray):** Todo premio pasa por auditoría de manos, IP y *device fingerprint* (`Security.AntiFraud`) siguiendo el flujo inmutable:
   $$\text{Won} \rightarrow \text{PendingKyc} \rightarrow \text{AntiFraudAudit (24--48h)} \rightarrow \text{Approved} \rightarrow \text{PayoutQueued} \rightarrow \text{Disbursed} \rightarrow \text{Reconciled}$$
3. **Titularidad Estricta AML (Ray):** El nombre legal verificado mediante `IKycProvider` (Sumsub/Veriff) debe coincidir exactamente con el titular de la cuenta receptora.
4. **Rieles Auditables Cerrados (Ray):**
   * **Premios $< \text{USD } 50$:** Tarjetas regalo digitales vía API (ej. Tremendous: Amazon, Apple, Visa prepago) para reducir comisiones y fricción operativa.
   * **Premios $\ge \text{USD } 50$:** Transferencia vía plataforma de dispersión masiva auditable (Wise Business, Payoneer, Tipalti o PayPal Payouts).
   * **Cripto (USDT/USDC):** Desactivado por defecto en Fase 1; solo evaluable bajo validación legal escrita y *wallet screening* AML.

### 3.2 Checklist de Cumplimiento para Apple App Store y Google Play (Propiedad: Josué + Ray)
- [ ] Separación visual y funcional total entre la tienda in-app (Carril A) y los *Freerolls* (Carril B) *(Josué)*.
- [ ] Bases Oficiales accesibles dentro de cada *Freeroll* (edad 18+, países excluidos, criterios de desempate, ventana de auditoría 24–48 h y plazo de entrega) *(Josué + Legal)*.
- [ ] Descargo explícito en pantalla indicando que **Apple Inc. y Google LLC no patrocinan ni están asociados con la promoción** *(Josué)*.
- [ ] Verificación KYC y selección de método de cobro ejecutados exclusivamente fuera de las tiendas en el portal web `prizes.tudominio.com` *(Ray + Josué)*.
- [ ] Inscripción en *Apple Small Business Program* y programa de tarifa reducida de Google Play ($15\%$ de comisión hasta $\text{USD } 1\text{M/año}$) *(Angel)*.

### 3.3 Blindaje Bancario y de Contracargos (Propiedad: Angel + Ray)
* Contar con **Opinión Legal escrita (*Legal Opinion*)** antes de escalar volumen para presentarla a Stripe y al banco comercial.
* Operar cuentas bancarias separadas: una cuenta para ingresos comerciales (Apple/Google/Stripe) y una cuenta/subcuenta dedicada para el presupuesto de marketing de premios (`MarketingPrizePool`).
* Activar 3D Secure en Stripe, descriptores claros en extractos bancarios y suspensión automática ante contracargos fraudulentos (*Friendly Fraud*).

---

## 4. Presupuesto Operativo — Fase 1 vs. Inversión de Salto a Fase 2

### 4.1 Presupuesto Operativo Fase 1 (Meses 1 a 12 — Sin Costo de Licencia de Juego)

| Categoría | Concepto Concreto | Costo Estimado (USD) | Periodicidad |
| :--- | :--- | :---: | :--- |
| **Legal y Compliance Inicial** | Constitución societaria + *Legal Opinion* (Social/Freerolls) + Términos, Privacidad y Bases | $8,000\text{ -- }18,000$ | Único inicial |
| **Infraestructura Cloud** | AWS (ECS Fargate, RDS Multi-AZ, Redis, GameLift multi-mesa, S3/KMS) + Cloudflare Pro/Business | $1,200\text{ -- }3,500$ | Mensual (escala con MAU) |
| **Tiendas Móviles** | Apple Developer ($\text{USD } 99$/año) + Google Play Console ($\text{USD } 25$ único) | $124$ | Anual / Único |
| **Verificación KYC** | Sumsub / Veriff (aplicado únicamente a ganadores que reclaman premio) | $1.00\text{ -- }2.50$ | Por ganador |
| **Procesamiento Carril A** | Stripe ($\sim 2.9\% + \text{USD } 0.30$) · Apple/Google IAP ($15\%$ bajo Small Business Program) | Variable | Sobre venta |
| **Fondo de Premios (*Freerolls*)** | Presupuesto topado de marketing (`MarketingPrizePool`) | $2,000\text{ -- }5,000$ | Mensual (controlado) |
| **Operación y Antifraude** | Revisión manual 24–48 h, soporte, moderación y contabilidad | $1,500\text{ -- }3,000$ | Mensual |

*Nota: No incluye la nómina del equipo de 4 especialistas (presupuestada por separado).*

* **Estimación operativa no salarial Año 1 (Fase 1):** **USD 65,000 – 140,000/año**, $100\%$ modulable según tracción real.
* **Regla de control de caja:** El presupuesto mensual de `MarketingPrizePool` se revisa mes a mes para que el costo de adquisición más premios se mantenga dentro del margen neto de ingresos sociales, VIP y patrocinios.

### 4.2 Inversión Incremental al Activar Fase 2 (Dinero Real Licenciado)

| Jurisdicción Objetivo | Regulador y Ventana | Costo Total Año 1 (Licencia + Estructura + Compliance) | Certificación RNG + Liquidez / Reservas |
| :--- | :--- | :--- | :--- |
| **Curazao (Opción Equilibrada)** | Curaçao Gaming Authority (CGA — Ley LOK) · 5–8 meses | $\text{USD } 65,000\text{ -- }110,000$ *(contemplar sustancia local obligatoria desde abril de 2027)* | RNG (GLI/iTech Labs): $\text{USD } 10,000\text{ -- }18,000$ + Liquidez operativa: $\text{USD } 25,000\text{ -- }50,000$ + PSP *High-Risk* ($5\%\text{--}9\%$ + *Rolling Reserve* $5\%\text{--}10\%$ por 180 días). |
| **Isla de Man (Tier-1 Premium)** | Gambling Supervision Commission (GSC) · 5–8 meses | $\text{USD } 130,000\text{ -- }220,000+$ | RNG: $\text{USD } 15,000\text{ -- }25,000$ + Liquidez operativa: $\text{USD } 50,000\text{ -- }100,000+$ + directores/sustancia local. |
| **Malta (Tier-1 Europa)** | Malta Gaming Authority (MGA) · 6–12 meses | $\text{USD } 160,000\text{ -- }280,000+$ | Capital social mínimo desembolsado + auditoría integral + estructura local completa. |

*Decisión cerrada:* Se descarta operar bajo licencias de baja reputación (ej. Anjouan) si la meta estratégica es acceder a banca tradicional, Curazao LOK o licencias Tier-1 bajo la misma estructura societaria.

---

## 5. Criterios Go / No-Go (Lanzamiento Fase 1 y Salto a Fase 2)

### 5.1 Gate de Lanzamiento Fase 1 (Fin de Semana 11)
La plataforma **solo sale a producción pública** si los 6 criterios están firmados por su responsable:
- [ ] *Legal Opinion* firmada, Términos/Bases publicados y reglas de *geo-fencing* activas en Cloudflare *(Angel + Legal)*.
- [ ] Cuentas de Apple, Google, Stripe, `IKycProvider` e `IPayoutProvider` aprobadas en producción *(Angel + Ray)*.
- [ ] Prueba de estrés superada ($\ge 500$ mesas / $\sim 3,000$ bots) con descuadre contable $= 0$ y restauración PITR verificada *(Angel + Cristian + Ray)*.
- [ ] Cortafuegos legal validado en pruebas E2E (imposibilidad técnica de convertir `PLAY_CHIPS` o restringir *freerolls* a VIP) *(Ray + Angel)*.
- [ ] Flujo de premios probado de punta a punta con ventana 24–48 h en `prizes.tudominio.com` *(Ray + Josué)*.
- [ ] Builds aprobados en revisión de App Store / Google Play y `MarketingPrizePool` fondeado con tope duro configurado *(Josué + Angel)*.

### 5.2 Gatillos Obligatorios de Transición hacia Fase 2 (Dinero Real)
No se compromete gasto de licencia ni integración *High-Risk* hasta cumplir simultáneamente los 3 hitos cuantitativos:

| # | Gatillo | Umbral Verificable | Qué Valida |
| :---: | :--- | :--- | :--- |
| **1** | **Liquidez P2P Orgánica** | $\ge 5,000\text{ -- }10,000\text{ MAU}$ con mesas 1v1, Sit & Go y *Freerolls* llenándose en horas pico. | Existe masa crítica real de jugadores humanos. |
| **2** | **Economía y Seguridad Probadas** | Retención Día 30 validada, CAC controlado y `Security.AntiFraud` + GameLift estables bajo tráfico real. | El producto retiene sin pérdidas por fraude ni fallos de infraestructura. |
| **3** | **Reserva Regulatoria Dedicada** | Caja libre de **USD 150,000 – 200,000** etiquetada exclusivamente para licencia, certificación RNG, banca/PSP y 12 meses de compliance. | Permite atravesar los 5–8 meses de licenciamiento sin poner en riesgo la operación. |

---

## 6. Cronograma Legal y Operativo Sincronizado con los 6 Sprints (Semanas 1–11)

| Ventana | Sprint Técnico | Entregables Legales, Financieros y Operativos | Coordinación con el Equipo |
| :--- | :--- | :--- | :--- |
| **Semana 1** | Sprint 1 | Definir entidad operadora; encargar **Legal Opinion** de Fase 1; entregar lista inicial de países permitidos/bloqueados. | **Angel** configura *geo-fencing* en Cloudflare; **Ray** recibe cuenta sandbox Stripe. |
| **Semanas 2–3** | Sprint 2 | Abrir cuentas corporativas de **Apple Developer** (solicitar *Small Business Program* $15\%$), **Google Play Console** y **Stripe**; cerrar catálogo y precios de `PLAY_CHIPS` y VIP. | **Josué** configura SDKs nativos IAP; **Ray** configura SKUs y webhooks en staging. |
| **Semanas 4–5** | Sprint 3 | Habilitar subcuenta bancaria dedicada para `MarketingPrizePool`; contratar y entregar credenciales sandbox/prod de `IKycProvider` (Sumsub/Veriff) e `IPayoutProvider` (Tremendous/Wise/Payoneer). | **Ray** integra validadores Carril A y prepara adaptadores Carril B; **Cristian** cierra esquema de torneos y auditoría. |
| **Semanas 6–7** | Sprint 4 | Aprobar redacción final de Términos de Uso, Política de Privacidad y Bases Oficiales de *Freerolls* (con descargo Apple/Google); definir calendario de horarios pico para liquidez inicial. | **Josué** incorpora Bases Oficiales y descargo en Pantalla 02; **Angel** valida SMS/OTP obligatorio en *freerolls*. |
| **Semanas 8–9** | Sprint 5 | Aprobar procedimiento operativo (SOP) de revisión antifraude 24–48 h; ejecutar prueba interna de punta a punta de un cobro real con monto simbólico. | **Ray + Josué** publican `prizes.tudominio.com`; **Angel + Cristian** validan alertas antifraude y tablas de auditoría. |
| **Semanas 10–11** | Sprint 6 | Enviar builds finales a revisión de App Store y Google Play; firmar **Gate de Lanzamiento Fase 1**; lanzar piloto controlado de *freerolls* con presupuesto acotado. | **Todo el equipo** ejecuta simulacro PITR (**Cristian**), estrés 3,000 bots (**Angel**), cuadre financiero (**Ray**) y publicación de builds (**Josué**). |

---

## 7. Matriz Unificada de Riesgos de Negocio y Controles

| Riesgo | Impacto | Control Obligatorio | Propietario Técnico |
| :--- | :---: | :--- | :--- |
| **Bots y multicuentas drenando `MarketingPrizePool`** | Muy Alto | SMS/OTP obligatorio para *freerolls* + bloqueo de IP/*device fingerprint* duplicados en tiempo real + auditoría manual 24–48 h previa a todo pago. | **Angel** + **Ray** |
| **Mesas vacías al lanzamiento (falta de liquidez P2P)** | Crítico | Concentrar tráfico inicial en formatos rápidos: **1 vs. 1**, **Sit & Go de 6 jugadores**, salas privadas con amigos y **Freerolls en horarios fijos**. | **Cristian** + **Josué** |
| **Rechazo en App Store / Google Play** | Alto | Cero vínculo entre IAP y premios, bases legales visibles, descargo oficial y reclamo/KYC fuera de la app (`prizes.tudominio.com`). | **Josué** + **Ray** |
| **Revisión o bloqueo bancario / Stripe** | Alto | *Legal Opinion* previa, cuentas bancarias separadas (ingresos comerciales vs. premios), 3D Secure y transparencia total con banco/PSP. | **Angel** + **Ray** |
| **Descuadre financiero o caída de servidores** | Crítico | Libro mayor inmutable ($\sum \text{Débitos} = \sum \text{Créditos}$), subcuenta `InPlayEscrow`, *checkpoints* `hand_histories`, reconciliación automática y PITR probado. | **Ray** + **Cristian** + **Angel** |
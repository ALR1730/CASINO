# Regla de Trabajo — Tamaño de Commits y Pull Requests (`ALR COMPANY`)

> Directriz oficial de ingeniería — **ALR COMPANY** (`AlrPokerPlatform`)  
> Líder y Founder: **Angel Luis Rosario**

## 1. Límites Obligatorios
- **Máximo `100` líneas cambiadas por commit** (`additions + deletions`).
- **Máximo `1,000` líneas cambiadas por Pull Request** (`additions + deletions`).
- **Revisión enfocada:** Todo PR debe ser revisable por una persona en una sola sesión sin fatiga cognitiva; quedan rechazados los PRs monolíticos que superen estos límites.

## 2. Aplicación Operativa
1. Dividir cualquier funcionalidad o bloque de infraestructura grande en **PRs atómicos o apilados (*stacked PRs*)** por capa o módulo (`Domain`, `Application`, `Infrastructure`, `Delivery`, `Network/Security`, `Data/Compute`, etc.).
2. Realizar **commits granulares** (`<= 100` líneas) con staging explícito (`git diff --cached --name-status`).
3. Cumplir simultáneamente el **Protocolo `ALPHA`** (`.alr/specs/<tarea>/plan.md`), **`BETA`**, **`DELTA`** y **`ZETA`**, verificados por el check automático `PR Size Guard` en CI.

## 3. Razón
La revisión humana efectiva, la trazabilidad de auditoría y los rollbacks seguros requieren cambios pequeños, coherentes y aislados.

# Cliente Flutter Multi-Plataforma + Portal Web de Premios (Propiedad: Josué)

Estructura *Feature-First* Zero-Trust alineada al Documento 02:
- `lib/core/`: Cliente HTTP/WS, Interceptor JWT con rotación automática, Feature Flags, DI y contratos congelados (`lib/core/contracts/v1_contracts.dart`).
- `lib/shared/`: Widgets reutilizables, formateadores enteros y badges regulatorios.
- `lib/features/auth_onboarding/`: Registro 18+, Login, Verificación SMS/OTP.
- `lib/features/lobby/`: Pantalla `01. Inicio - Lobby`.
- `lib/features/arena/`: Pantalla `02. Arena - Competencias` (Cash Social, 1v1, Sit & Go, Freerolls, Salas Privadas).
- `lib/features/profile/`: Pantalla `03. Perfil - Comunidad`.
- `lib/features/wallet_store/`: Pantalla `04. Billetera y Tienda Digital`.
- `lib/features/games/poker/`: Mesa autoritativa a 60 fps.
- `web_portal/prizes_portal/`: Interfaz desacoplada para `prizes.tudominio.com` (KYC + dispersión 24-48h).

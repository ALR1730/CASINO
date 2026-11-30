class ContractConstants {
  static const int minimumLegalAgeYears = 18;
  static const int accessTokenLifetimeMinutes = 15;
  static const int welcomeBonusPlayChips = 10000;
  static const String realtimeProtocolVersion = '1.0';
  static const int spikeTargetP95LatencyMs = 100;
}

class ApiErrorResponse {
  const ApiErrorResponse({
    required this.code,
    required this.message,
    required this.correlationId,
    this.fieldErrors,
  });

  final String code;
  final String message;
  final String correlationId;
  final Map<String, List<String>>? fieldErrors;

  factory ApiErrorResponse.fromJson(Map<String, dynamic> json) =>
      ApiErrorResponse(
        code: json['code'] as String,
        message: json['message'] as String,
        correlationId: json['correlationId'] as String,
        fieldErrors: (json['fieldErrors'] as Map<String, dynamic>?)?.map(
          (key, value) => MapEntry(
            key,
            (value as List<dynamic>).map((item) => item as String).toList(),
          ),
        ),
      );
}

class RegisterUserRequest {
  const RegisterUserRequest({
    required this.email,
    required this.password,
    required this.displayName,
    required this.birthDate,
    required this.countryCode,
  });

  final String email;
  final String password;
  final String displayName;
  final String birthDate; // ISO-8601 YYYY-MM-DD
  final String countryCode;

  Map<String, dynamic> toJson() => <String, dynamic>{
        'email': email,
        'password': password,
        'displayName': displayName,
        'birthDate': birthDate,
        'countryCode': countryCode,
      };
}

class LoginRequest {
  const LoginRequest({
    required this.email,
    required this.password,
  });

  final String email;
  final String password;

  Map<String, dynamic> toJson() => <String, dynamic>{
        'email': email,
        'password': password,
      };
}

class RefreshTokenRequest {
  const RefreshTokenRequest({required this.refreshToken});

  final String refreshToken;

  Map<String, dynamic> toJson() => <String, dynamic>{
        'refreshToken': refreshToken,
      };
}

class FeatureFlagsDto {
  const FeatureFlagsDto({
    required this.socialEnabled,
    required this.freerollsEnabled,
    required this.realMoneyEnabled,
  });

  final bool socialEnabled;
  final bool freerollsEnabled;
  final bool realMoneyEnabled;

  factory FeatureFlagsDto.fromJson(Map<String, dynamic> json) => FeatureFlagsDto(
        socialEnabled: json['socialEnabled'] as bool,
        freerollsEnabled: json['freerollsEnabled'] as bool,
        realMoneyEnabled: json['realMoneyEnabled'] as bool,
      );
}

class AuthSessionResponse {
  const AuthSessionResponse({
    required this.userId,
    required this.displayName,
    required this.countryCode,
    required this.kycStatus,
    required this.accessToken,
    required this.refreshToken,
    required this.accessTokenExpiresAtUtc,
    required this.featureFlags,
  });

  final String userId;
  final String displayName;
  final String countryCode;
  final String kycStatus;
  final String accessToken;
  final String refreshToken;
  final DateTime accessTokenExpiresAtUtc;
  final FeatureFlagsDto featureFlags;

  factory AuthSessionResponse.fromJson(Map<String, dynamic> json) =>
      AuthSessionResponse(
        userId: json['userId'] as String,
        displayName: json['displayName'] as String,
        countryCode: json['countryCode'] as String,
        kycStatus: json['kycStatus'] as String,
        accessToken: json['accessToken'] as String,
        refreshToken: json['refreshToken'] as String,
        accessTokenExpiresAtUtc:
            DateTime.parse(json['accessTokenExpiresAtUtc'] as String),
        featureFlags: FeatureFlagsDto.fromJson(
          json['featureFlags'] as Map<String, dynamic>,
        ),
      );
}

class WalletBalancesResponse {
  const WalletBalancesResponse({
    required this.userId,
    required this.playChipsAvailable,
    required this.playChipsInPlayEscrow,
    required this.promoPrizeUsdCentsAvailable,
    required this.promoPrizeUsdCentsPendingAudit,
    required this.realTokensEnabled,
  });

  final String userId;
  final int playChipsAvailable;
  final int playChipsInPlayEscrow;
  final int promoPrizeUsdCentsAvailable;
  final int promoPrizeUsdCentsPendingAudit;
  final bool realTokensEnabled;

  factory WalletBalancesResponse.fromJson(Map<String, dynamic> json) =>
      WalletBalancesResponse(
        userId: json['userId'] as String,
        playChipsAvailable: json['playChipsAvailable'] as int,
        playChipsInPlayEscrow: json['playChipsInPlayEscrow'] as int,
        promoPrizeUsdCentsAvailable: json['promoPrizeUsdCentsAvailable'] as int,
        promoPrizeUsdCentsPendingAudit:
            json['promoPrizeUsdCentsPendingAudit'] as int,
        realTokensEnabled: json['realTokensEnabled'] as bool,
      );
}

class LedgerMovementItemDto {
  const LedgerMovementItemDto({
    required this.transactionId,
    required this.transactionType,
    required this.currencyDomain,
    required this.direction,
    required this.amountMinorUnits,
    required this.createdAtUtc,
  });

  final String transactionId;
  final String transactionType;
  final String currencyDomain;
  final String direction;
  final int amountMinorUnits;
  final DateTime createdAtUtc;

  factory LedgerMovementItemDto.fromJson(Map<String, dynamic> json) =>
      LedgerMovementItemDto(
        transactionId: json['transactionId'] as String,
        transactionType: json['transactionType'] as String,
        currencyDomain: json['currencyDomain'] as String,
        direction: json['direction'] as String,
        amountMinorUnits: json['amountMinorUnits'] as int,
        createdAtUtc: DateTime.parse(json['createdAtUtc'] as String),
      );
}

class PagedWalletHistoryResponse {
  const PagedWalletHistoryResponse({
    required this.items,
    this.nextCursor,
  });

  final List<LedgerMovementItemDto> items;
  final String? nextCursor;

  factory PagedWalletHistoryResponse.fromJson(Map<String, dynamic> json) =>
      PagedWalletHistoryResponse(
        items: (json['items'] as List<dynamic>)
            .map((e) =>
                LedgerMovementItemDto.fromJson(e as Map<String, dynamic>))
            .toList(growable: false),
        nextCursor: json['nextCursor'] as String?,
      );
}

class CreateGameSessionTicketRequest {
  const CreateGameSessionTicketRequest({
    required this.tableId,
    required this.gameMode,
  });

  final String tableId;
  final String gameMode;

  Map<String, dynamic> toJson() => <String, dynamic>{
        'tableId': tableId,
        'gameMode': gameMode,
      };
}

class GameLiftConnectionResponse {
  const GameLiftConnectionResponse({
    required this.protocolVersion,
    required this.webSocketEndpoint,
    required this.playerSessionId,
    required this.tableId,
    required this.ticketExpiresAtUtc,
  });

  final String protocolVersion;
  final String webSocketEndpoint;
  final String playerSessionId;
  final String tableId;
  final DateTime ticketExpiresAtUtc;

  factory GameLiftConnectionResponse.fromJson(Map<String, dynamic> json) =>
      GameLiftConnectionResponse(
        protocolVersion: json['protocolVersion'] as String,
        webSocketEndpoint: json['webSocketEndpoint'] as String,
        playerSessionId: json['playerSessionId'] as String,
        tableId: json['tableId'] as String,
        ticketExpiresAtUtc:
            DateTime.parse(json['ticketExpiresAtUtc'] as String),
      );
}

class SpikePingCommand {
  const SpikePingCommand({
    required this.sequenceNumber,
    required this.clientTimestampUnixMs,
  });

  final int sequenceNumber;
  final int clientTimestampUnixMs;

  Map<String, dynamic> toJson() => <String, dynamic>{
        'sequenceNumber': sequenceNumber,
        'clientTimestampUnixMs': clientTimestampUnixMs,
      };
}

class SpikePongEvent {
  const SpikePongEvent({
    required this.sequenceNumber,
    required this.clientTimestampUnixMs,
    required this.serverTimestampUnixMs,
    required this.activeTablesInProcess,
  });

  final int sequenceNumber;
  final int clientTimestampUnixMs;
  final int serverTimestampUnixMs;
  final int activeTablesInProcess;

  int roundTripLatencyMs(int receivedTimestampUnixMs) =>
      receivedTimestampUnixMs - clientTimestampUnixMs;

  factory SpikePongEvent.fromJson(Map<String, dynamic> json) => SpikePongEvent(
        sequenceNumber: json['sequenceNumber'] as int,
        clientTimestampUnixMs: json['clientTimestampUnixMs'] as int,
        serverTimestampUnixMs: json['serverTimestampUnixMs'] as int,
        activeTablesInProcess: json['activeTablesInProcess'] as int,
      );
}

class SeatSnapshotDto {
  const SeatSnapshotDto({
    required this.seatIndex,
    required this.playerId,
    required this.displayName,
    required this.stackChips,
    required this.currentBetChips,
    required this.status,
    required this.hasHoleCards,
  });

  final int seatIndex;
  final String playerId;
  final String displayName;
  final int stackChips;
  final int currentBetChips;
  final String status;
  final bool hasHoleCards;

  factory SeatSnapshotDto.fromJson(Map<String, dynamic> json) =>
      SeatSnapshotDto(
        seatIndex: json['seatIndex'] as int,
        playerId: json['playerId'] as String,
        displayName: json['displayName'] as String,
        stackChips: json['stackChips'] as int,
        currentBetChips: json['currentBetChips'] as int,
        status: json['status'] as String,
        hasHoleCards: json['hasHoleCards'] as bool,
      );
}

class TableStateSnapshotEvent {
  const TableStateSnapshotEvent({
    required this.tableId,
    required this.handNumber,
    required this.phase,
    required this.mainPotChips,
    required this.communityCards,
    required this.localPlayerHoleCards,
    required this.seats,
    this.activeSeatIndex,
    this.turnDeadlineUtc,
  });

  final String tableId;
  final int handNumber;
  final String phase;
  final int mainPotChips;
  final List<String> communityCards;
  final List<String> localPlayerHoleCards;
  final int? activeSeatIndex;
  final DateTime? turnDeadlineUtc;
  final List<SeatSnapshotDto> seats;

  factory TableStateSnapshotEvent.fromJson(Map<String, dynamic> json) =>
      TableStateSnapshotEvent(
        tableId: json['tableId'] as String,
        handNumber: json['handNumber'] as int,
        phase: json['phase'] as String,
        mainPotChips: json['mainPotChips'] as int,
        communityCards: (json['communityCards'] as List<dynamic>)
            .map((card) => card as String)
            .toList(growable: false),
        localPlayerHoleCards: (json['localPlayerHoleCards'] as List<dynamic>)
            .map((card) => card as String)
            .toList(growable: false),
        activeSeatIndex: json['activeSeatIndex'] as int?,
        turnDeadlineUtc: json['turnDeadlineUtc'] != null
            ? DateTime.parse(json['turnDeadlineUtc'] as String)
            : null,
        seats: (json['seats'] as List<dynamic>)
            .map((seat) => SeatSnapshotDto.fromJson(seat as Map<String, dynamic>))
            .toList(growable: false),
      );
}

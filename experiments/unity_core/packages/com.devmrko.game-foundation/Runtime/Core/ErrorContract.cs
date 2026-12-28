using System;
using System.Collections.Generic;

namespace GameFoundation.Core
{
    /// <summary>
    /// Transport- and engine-independent failure classification,
    /// mirroring io.github.devmrko.foundation.core.error.ErrorCategory.
    /// </summary>
    public enum ErrorCategory
    {
        NotFound,
        Conflict,
        Validation,
        Unavailable
    }

    /// <summary>
    /// Declarative error contract shared by rule judgment and UI guidance,
    /// mirroring io.github.devmrko.foundation.core.error.ErrorDescriptor.
    /// </summary>
    public interface IErrorDescriptor
    {
        ErrorCategory Category { get; }
        string Code { get; }
        string SafeMessage { get; }
    }

    public sealed class ErrorDescriptor : IErrorDescriptor
    {
        public ErrorCategory Category { get; }
        public string Code { get; }
        public string SafeMessage { get; }

        public ErrorDescriptor(ErrorCategory category, string code, string safeMessage)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("code must not be blank", nameof(code));
            }
            if (string.IsNullOrWhiteSpace(safeMessage))
            {
                throw new ArgumentException("safeMessage must not be blank", nameof(safeMessage));
            }
            Category = category;
            Code = code;
            SafeMessage = safeMessage;
        }
    }

    /// <summary>
    /// Expected domain/rule failure with a stable machine code and safe player-facing message,
    /// mirroring io.github.devmrko.foundation.core.error.BusinessException.
    /// </summary>
    public sealed class GameBusinessException : Exception
    {
        public IErrorDescriptor Error { get; }
        public ErrorCategory Category => Error.Category;
        public string Code => Error.Code;

        public GameBusinessException(IErrorDescriptor error, Exception innerException = null)
            : base(RequireError(error).SafeMessage, innerException)
        {
            Error = error;
        }

        public GameBusinessException(ErrorCategory category, string code, string safeMessage, Exception innerException = null)
            : this(new ErrorDescriptor(category, code, safeMessage), innerException)
        {
        }

        private static IErrorDescriptor RequireError(IErrorDescriptor error)
        {
            if (error == null) throw new ArgumentNullException(nameof(error));
            return error;
        }
    }

    /// <summary>
    /// Standard session/kit errors shared across genres.
    /// </summary>
    public static class FoundationErrors
    {
        public static readonly ErrorDescriptor StaleRevision = new ErrorDescriptor(
            ErrorCategory.Conflict, "stale_revision", "게임 상태가 바뀌었습니다. 새 상태를 확인해 주세요.");

        public static readonly ErrorDescriptor InvalidCommand = new ErrorDescriptor(
            ErrorCategory.Validation, "invalid_command", "명령 형식이 올바르지 않습니다.");

        public static readonly ErrorDescriptor UnknownCommand = new ErrorDescriptor(
            ErrorCategory.Validation, "unknown_command", "지원하지 않는 명령입니다.");

        public static readonly ErrorDescriptor InvalidTimeStep = new ErrorDescriptor(
            ErrorCategory.Validation, "invalid_time_step", "시간 간격은 0~1초여야 합니다.");

        public static readonly ErrorDescriptor Unauthorized = new ErrorDescriptor(
            ErrorCategory.Conflict, "unauthorized", "이 명령을 실행할 권한이 없습니다.");

        public static readonly ErrorDescriptor SnapshotMismatch = new ErrorDescriptor(
            ErrorCategory.Validation, "snapshot_mismatch", "저장 형식 또는 게임 키트가 다릅니다.");

        public static readonly ErrorDescriptor RestoreUnsupported = new ErrorDescriptor(
            ErrorCategory.Unavailable, "restore_unsupported", "저장 복원은 아직 지원하지 않습니다.");
    }

    /// <summary>
    /// Shared pickup rejection descriptors so judgment and UI use the exact same code and safe message.
    /// </summary>
    public static class PickupErrors
    {
        public static readonly ErrorDescriptor OutOfRange = new ErrorDescriptor(
            ErrorCategory.Validation, PickupRejectionReason.OutOfRange, "상자 접촉 범위 밖입니다.");

        public static readonly ErrorDescriptor BoxRespawning = new ErrorDescriptor(
            ErrorCategory.Conflict, PickupRejectionReason.BoxRespawning, "상자가 재생성 대기 중입니다.");

        public static readonly ErrorDescriptor SlotOccupied = new ErrorDescriptor(
            ErrorCategory.Conflict, PickupRejectionReason.SlotOccupied, "아이템 보관 중 · 사용하면 다음 상자를 획득할 수 있습니다.");

        public static readonly ErrorDescriptor OpeningInProgress = new ErrorDescriptor(
            ErrorCategory.Conflict, PickupRejectionReason.OpeningInProgress, "다른 상자를 개봉 중입니다.");

        public static readonly ErrorDescriptor DuplicateRequest = new ErrorDescriptor(
            ErrorCategory.Conflict, PickupRejectionReason.DuplicateRequest, "이미 처리된 획득 요청입니다.");

        public static readonly ErrorDescriptor UnknownTarget = new ErrorDescriptor(
            ErrorCategory.NotFound, PickupRejectionReason.UnknownTarget, "상자 대상을 찾을 수 없습니다.");

        public static readonly ErrorDescriptor UnknownPlayer = new ErrorDescriptor(
            ErrorCategory.NotFound, PickupRejectionReason.UnknownPlayer, "플레이어 정보를 찾을 수 없습니다.");

        public static readonly ErrorDescriptor InvalidContact = new ErrorDescriptor(
            ErrorCategory.Validation, PickupRejectionReason.InvalidContact, "아이템 접촉 요청 형식이 올바르지 않습니다.");

        private static readonly Dictionary<string, ErrorDescriptor> ByCode = new Dictionary<string, ErrorDescriptor>
        {
            [OutOfRange.Code] = OutOfRange,
            [BoxRespawning.Code] = BoxRespawning,
            [SlotOccupied.Code] = SlotOccupied,
            [OpeningInProgress.Code] = OpeningInProgress,
            [DuplicateRequest.Code] = DuplicateRequest,
            [UnknownTarget.Code] = UnknownTarget,
            [UnknownPlayer.Code] = UnknownPlayer,
            [InvalidContact.Code] = InvalidContact
        };

        public static bool TryResolve(string code, out ErrorDescriptor descriptor)
        {
            descriptor = null;
            return !string.IsNullOrEmpty(code) && ByCode.TryGetValue(code, out descriptor);
        }
    }
}

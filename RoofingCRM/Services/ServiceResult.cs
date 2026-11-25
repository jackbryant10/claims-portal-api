using RoofingCRM.DataLayer;

namespace RoofingCRM.Services
{
    /// <summary>
    /// Outcome of a service call that can fail for a business reason. <see cref="Detail"/> is the
    /// user-facing explanation for this particular action; null falls back to a generic message.
    /// Controllers turn a failure into a problem response (see ApiControllerBase).
    /// </summary>
    public class ServiceResult
    {
        protected ServiceResult(ProcResult status, string? detail)
        {
            Status = status;
            Detail = detail;
        }

        public ProcResult Status { get; }
        public string? Detail { get; }
        public bool IsOk => Status == ProcResult.Ok;

        public static ServiceResult Ok() => new(ProcResult.Ok, null);

        public static ServiceResult Fail(ProcResult status, string? detail = null) => new(status, detail);

        /// <summary>Ok, or a failure carrying <paramref name="detail"/>.</summary>
        public static ServiceResult From(ProcResult status, string? detail = null) =>
            status == ProcResult.Ok ? Ok() : Fail(status, detail);
    }

    public class ServiceResult<T> : ServiceResult
    {
        private ServiceResult(ProcResult status, T? value, string? detail) : base(status, detail)
        {
            Value = value;
        }

        /// <summary>Set when <see cref="ServiceResult.IsOk"/>.</summary>
        public T? Value { get; }

        public static ServiceResult<T> Ok(T value) => new(ProcResult.Ok, value, null);

        public static new ServiceResult<T> Fail(ProcResult status, string? detail = null) => new(status, default, detail);
    }
}

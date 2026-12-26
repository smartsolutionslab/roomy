namespace SmartSolutionsLab.Roomy.SharedKernel.Results;

public readonly struct Result
{
    private Result(bool isSuccess, Error? error)
    {
        IsSuccess = isSuccess;
        this.error = error;
    }

    private readonly Error? error;

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error Error =>
        IsSuccess
            ? throw new InvalidOperationException("A successful result has no error.")
            : error ?? throw new InvalidOperationException("The result was never initialized.");

    public static Result Success() => new(true, null);

    public static Result Failure(Error error) => new(false, error);

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

    public static implicit operator Result(Error error) => Failure(error);

    public TResult Match<TResult>(Func<TResult> onSuccess, Func<Error, TResult> onFailure) =>
        IsSuccess ? onSuccess() : onFailure(Error);
}

public readonly struct Result<T>
{
    private Result(bool isSuccess, T? value, Error? error)
    {
        IsSuccess = isSuccess;
        this.value = value;
        this.error = error;
    }

    private readonly T? value;
    private readonly Error? error;

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public T Value =>
        IsSuccess ? value! : throw new InvalidOperationException("A failed result has no value.");

    public Error Error =>
        IsSuccess
            ? throw new InvalidOperationException("A successful result has no error.")
            : error ?? throw new InvalidOperationException("The result was never initialized.");

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(Error error) => new(false, default, error);

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure(error);

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<Error, TResult> onFailure) =>
        IsSuccess ? onSuccess(value!) : onFailure(Error);
}

namespace Chickxel.Core.Scripting;

/// <summary>
/// 스크립트 효과 호출 한 번(맨 위 선언 실행, <c>padding</c>, <c>render</c> 각각)에 거는 한도.
/// 넘으면 <see cref="ScriptEffectException"/>으로 그 호출만 멈추고 프로세스는 그대로 산다.
/// 값이 같으면 작업 스레드의 Jint 실행기를 같이 쓴다(값 비교 record).
/// <para>
/// <c>render</c>는 그림 크기에 비례하는 한도를 받는다(<see cref="ForPixels"/>): 아래 값은 바탕이고, 여백을 넣은 그림 픽셀마다
/// <see cref="StatementsPerPixel"/>·<see cref="TimePerPixel"/>·<see cref="MemoryPerPixel"/>가 더해진다. 빠른 경로와 Jint가 같은 값을 읽으므로
/// 멈추는 문장은 두 길에서 같다. 근거는 <c>측정/2026-11-01-스크립트-한도-크기-비례.md</c>.
/// </para>
/// </summary>
public sealed record ScriptLimits
{
    /// <summary>앱에서 쓰는 한도. 값을 고른 근거는 각 속성 설명에 있다.</summary>
    public static ScriptLimits Default { get; } = new();

    /// <summary>
    /// 호출 한 번의 시간 한도(Jint <c>TimeoutInterval</c>, 정규식 한 번의 한도도 같음). 대표 효과의 목표가 256²에서 50ms이므로
    /// 40배 여유를 둔다. 기계마다 속도가 달라 멈추는 지점이 달라지므로 실제로는 <see cref="MaxStatements"/>가 먼저 걸리게 잡는다.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// 호출 한 번에 실행할 수 있는 문장 수(Jint <c>MaxStatements</c>). 기계와 상관없이 같은 지점에서 멈추는 결정론적 한도다.
    /// 빛 지나가기 JS가 256²에서 약 53만 문장(약 100배 여유), 빈 반복이 이 한도에 닿는 데 약 0.8초라 시간 한도보다 먼저 걸린다.
    /// </summary>
    public long MaxStatements { get; init; } = 50_000_000;

    /// <summary>
    /// 호출 한 번에 새로 할당할 수 있는 바이트(Jint <c>LimitMemory</c>). Jint는 살아 있는 메모리가 아니라 그 스레드가 호출 동안
    /// 할당한 양을 세므로 버린 객체도 포함된다. 문자열을 두 배씩 늘리면 한도를 넘긴 뒤 한 번 더 할당하고 멈추므로(부록 B: 256MB 한도에 402MB)
    /// 실제 예산 512MB의 절반으로 잡는다. 픽셀마다 계산하는 스크립트는 256²에서 약 20~35MB를 할당한다(빛 지나가기 24MB).
    /// </summary>
    public long MemoryBytes { get; init; } = 256L << 20;

    /// <summary>JS 함수 호출 깊이(Jint <c>LimitRecursion</c>). .NET 스택이 넘치기 전에 멈추도록 낮게 둔다.</summary>
    public int MaxRecursion { get; init; } = 256;

    /// <summary>
    /// 배열 한 개의 최대 칸 수(Jint <c>MaxArraySize</c>). <c>img.data</c>도 배열이라 그림 크기 상한이 된다: 2048×2048 RGBA.
    /// </summary>
    public uint MaxArrayLength { get; init; } = 1u << 24;

    /// <summary>
    /// render 한도에 그림 픽셀마다 더하는 문장 수. 공식 효과 23개의 기본 설정에서 가장 많이 센 것이 픽셀당 약 47문장(터지기, 512²)이라
    /// 무거운 설정까지 10배 여유를 둔다. 2048²에서 int 최대(약 21억)에 닿는다.
    /// </summary>
    public int StatementsPerPixel { get; init; } = 500;

    /// <summary>
    /// render 한도에 그림 픽셀마다 더하는 시간(안전망). Jint에서 가장 느린 공식 효과가 픽셀당 약 28µs(터지기, 512²)라 3배 넘게 둔다 —
    /// 기계마다 다르므로 결정론적인 문장 한도가 먼저 걸리게 잡는다.
    /// </summary>
    public TimeSpan TimePerPixel { get; init; } = TimeSpan.FromTicks(1000); // 100µs

    /// <summary>
    /// render 한도에 그림 픽셀마다 더하는 할당 바이트(Jint는 호출 동안 할당한 양을 셈 — 버린 객체 포함). 공식 효과를 Jint로 돌려 가장 많이 할당한 것이
    /// 픽셀당 약 3KB(외곽선, 설정 최대, 512²)라 약 2배 둔다. 빠른 경로는 픽셀당 100B 아래다. 받은 스크립트가 큰 그림에서 메모리를 크게 잡지 못하게
    /// 여유를 좁게 잡는다(<c>측정/2026-11-02-스크립트-할당-한도.md</c>).
    /// </summary>
    public long MemoryPerPixel { get; init; } = 6L << 10;

    /// <summary>
    /// 취소할 수 있는 계산(작업 스레드의 화면 그리기·저장·내보내기 — <see cref="Patient"/>)에서 문장 한도에 곱하는 수. 빠른 경로는 Jint보다 수십 배 빨라서
    /// 위 한도로는 1초 안에 끝날 계산(소용돌이 선 516²에서 약 5억 문장·0.8초)도 끊긴다(<c>측정/2026-12-24-소용돌이-선-스크립트-한도.md</c>).
    /// 그런 자리는 기다리는 동안 이전 결과와 진행이 보이고 바꾸면 취소되므로 앱이 굳지 않는다. 무한 반복은 그래도 이 몫이나 시간 한도에서 멈춘다.
    /// </summary>
    public int PatientFactor { get; init; } = 10;

    /// <summary>
    /// 취소할 수 있는 계산의 한도: 문장 한도(바탕·픽셀당)를 <see cref="PatientFactor"/>배로. 시간·메모리는 그대로다.
    /// 바탕 한도에만 부르고 그 뒤에 <see cref="ForPixels"/>를 부른다.
    /// </summary>
    public ScriptLimits Patient() => PatientFactor <= 1 ? this : this with
    {
        MaxStatements = MaxStatements * PatientFactor,
        StatementsPerPixel = (int)Math.Min(int.MaxValue, (long)StatementsPerPixel * PatientFactor),
        PatientFactor = 1,
    };

    /// <summary>
    /// <see cref="ForPixels"/>가 늘린 시간 한도의 상한(바탕 <see cref="Timeout"/>이 더 크면 바탕). 픽셀 몫만으로는 16384²에서 7시간이 넘어
    /// 호스트 함수(<c>ctx.frameSource</c> 등 문장으로 세지 않는 일)를 되풀이하는 스크립트가 그만큼 붙잡을 수 있다. 10분은 Jint가 받는 가장 큰 그림
    /// (<see cref="MaxArrayLength"/> = 2048², 약 7분)보다 커서 Jint 한도는 그대로이고, 빠른 경로는 16384²에서도 픽셀당 약 2.2µs를 받아
    /// 공식 효과(Jint의 40~100분의 1, 빛 지나가기 256²에서 픽셀당 약 10ns)보다 넉넉하다(<c>측정/2026-11-01-스크립트-빠른-경로.md</c>).
    /// </summary>
    public TimeSpan MaxTimeout { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// <see cref="ForPixels"/>가 늘린 할당 한도의 상한(바탕 <see cref="MemoryBytes"/>가 더 크면 바탕). 픽셀 몫만으로는 2048²에서 약 24GiB,
    /// 16384²에서 1.5TiB까지 할당을 허락한다. 공식 효과가 가장 많이 할당하는 경우는 Jint가 받는 가장 큰 그림(2048²)에서 외곽선(설정 최대, 픽셀당 약 3KB)
    /// 약 11.8GiB, 빠른 경로(스크립트가 만든 배열만 셈)의 16384²에서 잔상(픽셀당 약 65B) 약 16.3GiB라, 둘 다 약 2배 넉넉한 32GiB로 둔다
    /// (<c>측정/2026-11-02-스크립트-할당-한도.md</c>).
    /// </summary>
    public long MaxMemoryBytes { get; init; } = 32L << 30;

    /// <summary>
    /// 여백을 넣은 그림 <paramref name="pixels"/>개에 render를 돌릴 때의 한도: 문장·시간·메모리에 픽셀 비례 몫을 더한다(모두 long — 16384²에서도 넘치지 않음).
    /// 시간·메모리는 <see cref="MaxTimeout"/>·<see cref="MaxMemoryBytes"/>에서 멈춘다(바탕보다 줄이지는 않음).
    /// 같은 크기면 늘 같은 값이라 결정론적이다. Jint는 문장 한도를 int로만 받으므로 int 최대에서 멈추지만 Jint가 받는 그림(<see cref="MaxArrayLength"/>)
    /// 안에서는 닿지 않는다. 빠른 경로는 long 그대로 센다.
    /// </summary>
    public ScriptLimits ForPixels(long pixels) => pixels <= 0 ? this : this with
    {
        MaxStatements = MaxStatements + Math.Min(long.MaxValue / 4, (long)StatementsPerPixel * pixels),
        Timeout = TimeSpan.FromTicks(Math.Min(Math.Max(MaxTimeout.Ticks, Timeout.Ticks),
            Timeout.Ticks + Math.Min(TimeSpan.MaxValue.Ticks / 4, TimePerPixel.Ticks * pixels))),
        MemoryBytes = Math.Min(Math.Max(MaxMemoryBytes, MemoryBytes), MemoryBytes + Math.Min(long.MaxValue / 4, MemoryPerPixel * pixels)),
    };
}

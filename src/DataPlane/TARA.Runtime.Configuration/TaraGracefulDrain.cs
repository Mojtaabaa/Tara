namespace TARA.Runtime.Configuration;

public sealed class TaraGracefulDrainState
{
    private int _draining;

    public bool IsDraining => Interlocked.CompareExchange(ref _draining, 0, 0) == 1;

    public void BeginDrain() => Interlocked.Exchange(ref _draining, 1);
}
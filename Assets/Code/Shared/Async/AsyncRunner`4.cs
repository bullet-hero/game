using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace BH.Shared.Async
{
    public class AsyncRunner<T1, T2, T3, T4> : IDisposable
    {
        private readonly Func<T1, T2, T3, T4, CancellationToken, UniTask> _action;
        private readonly float _delay;
        
        private CancellationTokenSource _cts;
        
        public AsyncRunner(Func<T1, T2, T3, T4, CancellationToken, UniTask> action, float delay = 0f)
        {
            _action = action;
            _delay = delay;
            _cts = new CancellationTokenSource();
        }
        public void Cancel()
        {
            _cts.Cancel();
        }
        public void Dispose()
        {
            _cts.Dispose();
        }

        public async void CallAsync(T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            _cts.Cancel();
            _cts = new CancellationTokenSource();
            try
            {
                if (_delay != 0f)
                    await UniTask.WaitForSeconds(_delay, cancellationToken: _cts.Token);
                await _action(arg1, arg2, arg3, arg4, _cts.Token);
            }
            catch (OperationCanceledException) { }
        }
        public async UniTask CallTaskAsync(T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            _cts.Cancel();
            _cts = new CancellationTokenSource();
            try
            {
                if (_delay != 0f)
                    await UniTask.WaitForSeconds(_delay, cancellationToken: _cts.Token);
                await _action(arg1, arg2, arg3, arg4, _cts.Token);
            }
            catch (OperationCanceledException) { }
        }
    }
}
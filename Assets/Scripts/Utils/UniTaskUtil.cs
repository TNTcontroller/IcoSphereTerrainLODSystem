using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;



public static class UniTaskUtil
{
    /// <summary>
    /// 只能找到场景中为active的GO
    /// ----用法示例----
    /// try
    /// {
    ///     var go = await UniTaskUtil.FindUntilExists(
    ///         "Name",
    ///         TimeSpan.FromSeconds(1),
    ///         token,
    ///         timeout: TimeSpan.FromSeconds(10)
    ///     );
    ///
    ///     Debug.Log($"Found: {go.name}");
    /// }
    /// catch (OperationCanceledException)
    /// {
    ///     Debug.Log("Find canceled");
    /// }
    /// catch (TimeoutException e)
    /// {
    ///     Debug.LogWarning(e.Message);
    /// }
    /// </summary>
    /// <param name="name"></param>
    /// <param name="interval"></param>
    /// <param name="token"></param>
    /// <param name="timeout"></param>
    /// <returns></returns>
    /// <exception cref="TimeoutException"></exception>
    public static async UniTask<GameObject> FindUntilExists(
        string name,
        TimeSpan interval,
        CancellationToken token,
        TimeSpan? timeout = null
        )
    {
        float startTime = Time.realtimeSinceStartup;
        while (true)
        {
            token.ThrowIfCancellationRequested();

            var go = GameObject.Find(name);
            if (go != null)
                return go;

            if (timeout.HasValue &&
                Time.realtimeSinceStartup - startTime > (float)timeout.Value.TotalSeconds)
            {
                throw new TimeoutException($"GameObject '{name}' not found within {timeout.Value}");
            }

            await UniTask.Delay(
                interval,
                DelayType.Realtime,
                cancellationToken: token
                );
        }
    }

    /// <summary>
    /// 只能找到场景中为Active的GO
    /// </summary>
    /// <param name="interval"></param>
    /// <param name="token"></param>
    /// <param name="timeout"></param>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    /// <exception cref="TimeoutException"></exception>
    public static async UniTask<T> FindUntilExists<T>(
        TimeSpan interval,
        CancellationToken token,
        TimeSpan? timeout = null
        ) where T : UnityEngine.Object
    {
        float startTime = Time.realtimeSinceStartup;
        while (true)
        {
            token.ThrowIfCancellationRequested();

            var go = UnityEngine.Object.FindObjectOfType<T>();
            if (go != null)
                return go;

            if (timeout.HasValue &&
                Time.realtimeSinceStartup - startTime > (float)timeout.Value.TotalSeconds)
            {
                throw new TimeoutException($"GameObject of type '{typeof(T).Name}' not found within {timeout.Value}");
            }

            await UniTask.Delay(
                interval,
                DelayType.Realtime,
                cancellationToken: token
                );
        }
    }
}

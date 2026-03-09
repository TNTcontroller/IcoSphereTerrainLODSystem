using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MonoSingleton<T> : MonoBehaviour where T : MonoBehaviour
{
    public bool isGlobal = true;
    static T _instance;

    public static T Instance
    {
        get
        {
            if(_instance == null)
            {
                _instance = (T)FindObjectOfType<T>();
            }
            return _instance;
        }
    }

    private void Awake()
    {
        if(isGlobal) //全局
        {
            if(_instance!=null && _instance != this.gameObject.GetComponent<T>())
            {
                Destroy(this.gameObject);
                Debug.LogError(typeof(T) + "的全局MonoSingleton重复创建，已销毁新创建的对象");
                return;
            }
            DontDestroyOnLoad(this.gameObject);
            _instance = this.gameObject.GetComponent<T>();
        }
        else
        {
            if(_instance != null && _instance != this.gameObject.GetComponent<T>())
            {
                Destroy(this.gameObject);
                Debug.LogError(typeof(T) + "的局部MonoSingleton重复创建，请检查该场景中是否有多个该单例对象");
                return;
            }
        }
        this.OnAwake();
    }

    protected virtual void OnAwake()
    {
        Debug.Log(typeof(T) + "的MonoSingleton初始化Awake");
    }

}
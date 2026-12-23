using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public class PKFxPackDependent : MonoBehaviour
{
    private IEnumerator _WaitForPack()
    {
        do
        {
            yield return null;
        } while (!PKFxManager.m_PackCopied);
    }

    private IEnumerator _WaitForPackLoaded()
    {
        do
        {
            yield return null;
        } while (!PKFxManager.m_PackLoaded);
    }

    public Coroutine WaitForPack(bool isLoaded)
    {
        string coroutine = isLoaded
            ? nameof(_WaitForPack)
            : nameof(_WaitForPackLoaded);
        return StartCoroutine(coroutine);
    }

    private bool checkHash(KeyValuePair<string, string> entry, List<KeyValuePair<string, string>> deviceContent)
    {
        foreach (KeyValuePair<string, string> deviceEntry in deviceContent)
        {
            if (deviceEntry.Key == entry.Key)
            {
                return deviceEntry.Value == entry.Value;
            }
        }

        return false;
    }

    public virtual void BaseInitialize()
    {
        if (!PKFxManager.m_PackLoaded)
        {
            PKFxManager.Startup();
            StartCoroutine(nameof(CopyPackAsyncOnAndroid));
            WaitForPack(false);
            if (Application.platform != RuntimePlatform.Android && !PKFxManager.TryLoadPackRelative())
            {
                PKFxManager.LoadPack(PKFxManager.m_PackPath + "/PackFx");
            }

            PKFxManager.m_PackLoaded = true;
        }
    }

    private void Start()
    {
        BaseInitialize();
    }

    private IEnumerator CopyPackAsyncOnAndroid()
    {
        // TODO DECOMP looked completely broken (looks like a hack for Android anyway)
        PKFxManager.m_PackCopied = true;
        yield break;
    }
}
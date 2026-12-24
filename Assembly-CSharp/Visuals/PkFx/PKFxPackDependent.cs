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
#if !HEADLESS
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
#endif
    }

    private void Start()
    {
        BaseInitialize();
    }

    private IEnumerator CopyPackAsyncOnAndroid()
    {
        if (Application.platform == RuntimePlatform.Android)
        {
            string fromPath = Application.streamingAssetsPath + "/";
            string toPath = Application.persistentDataPath + "/";
            List<KeyValuePair<string, string>> archiveContent = new List<KeyValuePair<string, string>>();
            WWW www = new WWW(fromPath + "Index.txt");
            yield return www;

            byte[] indexOf = www.bytes;
            string[] lines = Encoding.ASCII.GetString(indexOf).Split('\n');
            foreach (string text in lines)
            {
                if (text.Length > 1)
                {
                    string key = text.Substring(0, text.LastIndexOf(':'));
                    string value = text.Substring(text.LastIndexOf(':'));
                    archiveContent.Add(new KeyValuePair<string, string>(key, value));
                }
            }

            if (File.Exists(toPath + "Index.txt"))
            {
                List<KeyValuePair<string, string>> deviceContent = new List<KeyValuePair<string, string>>();
                StreamReader sr = new StreamReader(toPath + "Index.txt");
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    string key = line.Substring(0, line.LastIndexOf(':'));
                    string value = line.Substring(line.LastIndexOf(':'));
                    deviceContent.Add(new KeyValuePair<string, string>(key, value));
                }

                sr.Close();

                foreach (KeyValuePair<string, string> entry in archiveContent)
                {
                    if (!checkHash(entry, deviceContent))
                    {
                        Debug.Log("[PKFX] " + fromPath + entry.Key + " : file doesn't exist or hash differs");
                        www = new WWW(fromPath + entry.Key);
                        yield return www;

                        string dir = new string((toPath + entry.Key).ToCharArray(), 0, toPath.Length + entry.Key.LastIndexOf('/'));
                        if (!Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                        }

                        File.WriteAllBytes(toPath + entry.Key, www.bytes);
                    }
                }
            }
            else
            {
                Debug.Log("[PKFX] No pack index found, copy everything!");
                foreach (KeyValuePair<string, string> entry in archiveContent)
                {
                    www = new WWW(fromPath + entry.Key);
                    yield return www;

                    string dir = new string((toPath + entry.Key).ToCharArray(), 0, toPath.Length + entry.Key.LastIndexOf('/'));
                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    File.WriteAllBytes(toPath + entry.Key, www.bytes);
                }
            }

            File.WriteAllBytes(toPath + "Index.txt", indexOf);
            PKFxManager.LoadPack(Application.persistentDataPath + "/PackFx/");
            PKFxManager.m_PackLoaded = true;
        }

        PKFxManager.m_PackCopied = true;
        yield return null;
    }
}
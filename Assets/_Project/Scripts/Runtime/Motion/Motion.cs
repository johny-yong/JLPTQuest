using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    /*
        A tiny tween runner for UI motion, on unscaled time so it keeps moving through pauses and freeze frames.
        One tween per key: starting a new one on the same key stops the old one, so taps can't stack up.
        Tweens tied to a Unity object stop by themselves once that object is destroyed.
    */
    public static class Motion
    {
        private class Runner : MonoBehaviour { }

        private static Runner runner;
        private static readonly Dictionary<object, Coroutine> running = new Dictionary<object, Coroutine>();

        private static Runner Get()
        {
            if (runner == null)
            {
                var go = new GameObject("Motion");
                UnityEngine.Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
                running.Clear();
            }
            return runner;
        }

        public static Coroutine Start(IEnumerator routine) => Get().StartCoroutine(routine);

        public static void Tween(object key, float seconds, Action<float> step, Action done = null, float delay = 0f)
        {
            Stop(key);
            Coroutine routine = Get().StartCoroutine(Run(key, seconds, step, done, delay));
            if (key != null) running[key] = routine;
        }

        public static void Stop(object key)
        {
            if (key == null || runner == null) return;
            if (running.TryGetValue(key, out Coroutine routine) && routine != null) runner.StopCoroutine(routine);
            running.Remove(key);
        }

        private static IEnumerator Run(object key, float seconds, Action<float> step, Action done, float delay)
        {
            var owner = key as UnityEngine.Object;
            bool tied = owner != null;
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            float t = 0f;
            while (t < 1f)
            {
                if (tied && owner == null) yield break;
                t = seconds <= 0f ? 1f : Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
                step(t);
                if (t < 1f) yield return null;
            }
            if (key != null) running.Remove(key);
            if (!tied || owner != null) done?.Invoke();
        }

        //Easing, t from 0 to 1
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static float OutQuint(float t) => 1f - Mathf.Pow(1f - t, 5f);
        public static float OutBack(float t, float overshoot = 1.7f)
        {
            float c3 = overshoot + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + overshoot * Mathf.Pow(t - 1f, 2f);
        }

        //Pops one thing in: a little small and see-through, then a springy settle. Scale and alpha only, layout groups never notice
        public static void PopIn(Transform target, float delay = 0f, float from = 0.86f, float seconds = 0.42f)
        {
            if (target == null) return;
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>(); //Not ??, Unity's fake null slips past it
            Vector3 rest = Vector3.one;
            target.localScale = rest * from;
            group.alpha = 0f;
            Tween(target, seconds, t => target.localScale = Vector3.LerpUnclamped(rest * from, rest, OutBack(t, 2.2f)), null, delay);
            Tween(group, seconds * 0.4f, t => group.alpha = t, null, delay); //Own key, so a tap mid-pop can't leave it see-through
        }

        /*
            Buttons and cards on a screen arrive one after another instead of all at once.
            Only the first dozen get the stagger, a list of a hundred kana would take forever, so the rest just appear.
        */
        public static void Stagger(Transform root, float startDelay = 0.06f, float step = 0.035f, int max = 12)
        {
            if (root == null) return;
            int count = 0;
            foreach (Selectable item in root.GetComponentsInChildren<Selectable>(false))
            {
                if (item is Scrollbar || item is Slider) continue;
                if (!item.gameObject.activeInHierarchy || item.transform == root) continue;
                if (item is Button button && button.transition == Selectable.Transition.None && item.GetComponent<Graphic>() is TMPro.TMP_Text) continue;
                if (count >= max) break;
                PopIn(item.transform, startDelay + step * count++);
            }
        }
    }
}

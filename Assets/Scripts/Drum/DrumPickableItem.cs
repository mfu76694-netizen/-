using System.Collections.Generic;
using UnityEngine;

namespace Drum
{
    [DisallowMultipleComponent]
    public class DrumPickableItem : MonoBehaviour
    {
        [SerializeField] string displayName;
        [SerializeField] List<string> tags = new List<string>();

        public string DisplayName => displayName;
        public IReadOnlyList<string> Tags => tags;

        public void Configure(string display, IList<string> srcTags)
        {
            displayName = display;
            tags.Clear();
            if (srcTags == null)
                return;
            for (var i = 0; i < srcTags.Count; i++)
            {
                var t = srcTags[i];
                if (!string.IsNullOrEmpty(t))
                    tags.Add(t);
            }
        }

        /// <summary>便捷：单标签写入（与多标签 Configure 等价）。</summary>
        public void Configure(string display, string singleTag)
        {
            if (string.IsNullOrEmpty(singleTag))
                Configure(display, (IList<string>)null);
            else
                Configure(display, new List<string> { singleTag });
        }

        public bool HasTag(string tag)
        {
            if (string.IsNullOrEmpty(tag))
                return false;
            for (var i = 0; i < tags.Count; i++)
            {
                if (tags[i] == tag)
                    return true;
            }

            return false;
        }

        public void RemoveFromPlay()
        {
            Destroy(gameObject);
        }
    }
}

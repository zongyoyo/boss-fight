using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 每幀把自己擺到 target 的位置加 offset（不跟著轉）：狂戰貓場景的雨跟著主鏡頭，雨絲永遠直直落下。純視覺。
    /// </summary>
    [DisallowMultipleComponent]
    public class FollowPosition : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Vector3 offset;

        void LateUpdate()
        {
            if (target != null) transform.position = target.position + offset;
        }
    }
}

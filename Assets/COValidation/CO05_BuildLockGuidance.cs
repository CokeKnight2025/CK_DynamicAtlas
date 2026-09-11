using UnityEngine;

namespace CK.DynamicAtlas.COValidation
{
    /// <summary>
    /// 人工验证节点 4-5（构建锁冲突）场景引导组件。
    /// 本节点为构建期验证，无需 Play；实际执行走菜单
    /// Tools/CO/4-5 BuildLock/Step 1 → Step 2（见 Assets/Editor/CO/CO05_BuildLockConflict.cs）。
    /// </summary>
    public sealed class CO05_BuildLockGuidance : MonoBehaviour
    {
        private void Start()
        {
            Debug.Log("[CO-02/03] 本节点为构建期验证，无需 Play。操作步骤：");
            Debug.Log("[CO-02/03]  1. 菜单 Tools/CO/4-5 BuildLock/Step 1. Baseline");
            Debug.Log("[CO-02/03]  2. 菜单 Tools/CO/4-5 BuildLock/Step 2. Lock + Rebuild");
            Debug.Log("[CO-02/03]  3. 按 Console 输出的 [判定1~4] 逐项核对，全 ✔ 即 PASS");
        }
    }
}

# v1.3.2 鼠标右键兼容性

[Issue #1](https://github.com/TTZW1001/KeyPulse/issues/1) 由 @7peanuts 报告。Windows 11 build 26100 上使用 MouseInc 2.13.4 复现。关闭 MouseInc 时，三次右键单击产生三对 Raw Input 事件。开启后产生六对，重启 MouseInc 后结果一致。验收版在实机上计为三次，重构前后回放三组样本均计为三次。

## 规则边界

诊断时用低级鼠标钩子确认补发事件带有 `LLMHF_INJECTED`。生产代码只使用 Raw Input。`RawInputService` 传递设备句柄和扩展信息，`MouseInputCompatibility` 仅在设备句柄为空且扩展值为 `0x1603ABD9` 时移除右键按下和释放位。同包的其他按键、滚轮和移动继续参与统计。

扩展值来自实测，其他版本可能变化。若其他程序产生相同组合，其右键操作也会被忽略。精确式触摸板可能上报空句柄，不能仅凭此条件过滤。两条通道缺少共同事件编号，注入也可能代表用户通过辅助功能完成的有效操作。规则无需常驻钩子、事件配对队列或时间防抖。历史聚合数据无法可靠反推重复次数。

## 验证

- `MouseGestureTests` 覆盖五键快速点击、拖拽返回原点、不同设备的不同按键交错、物理与补发事件对点击总数、小时统计和热力图的影响。
- `RawMouseParserTests` 覆盖空设备、不同扩展值、真实设备携带相同标记以及混合事件包。
- 在鼠标页记录右键基数，分别关闭和开启 MouseInc 后单击三次，每次按 Esc 收起菜单。预期各增加三次。快速点两次应增加两次，超过系统阈值的拖拽应增加零次。

参考 [Windows RAWINPUTHEADER](https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-rawinputheader) 和 [MSLLHOOKSTRUCT](https://learn.microsoft.com/windows/win32/api/winuser/ns-winuser-msllhookstruct)。

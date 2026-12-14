# 更新日志

## v1.3.2

- 修复 MouseInc 2.13.4 开启时，右键单击可能被统计两次的问题。修复从升级后生效，历史记录保留原值。
- 提供 Windows x64 便携版和安装包，两者共用本机统计和设置。可通过 `checksums.txt` 核对 SHA-256。

特别感谢 [@7peanuts](https://github.com/7peanuts) 在 [Issue #1](https://github.com/TTZW1001/KeyPulse/issues/1) 中提供录屏、对比多款鼠标，并协助确认退出 MouseInc 后计数恢复正常。

## v1.3.1

- 修复鼠标页滚动卡顿，减少实时刷新时重复构建屏幕热力图的开销。

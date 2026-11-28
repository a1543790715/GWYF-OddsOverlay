==============================================================
 赌场胜率悬浮窗 (GWYF Odds Overlay)
 适用游戏: Gamble With Your Friends
==============================================================

【这是什么】
  站在赌场任意一台机器前, 屏幕旁会浮出一块半透明面板, 实时显示这台机器的:
    · 中奖概率
    · 期望回报率 (RTP) / 庄家优势
    · 下一局预测 (橙色, 需要你是房主)
  附带反向工程分析: ANALYSIS.md
  详细使用说明: MANUAL.md

【安装】
  1. 把整个文件夹解压到任意位置 (桌面也可以, 不必放进游戏目录)
  2. 完全退出游戏 (任务栏右键退出, 不要只是最小化)
  3. 双击  INSTALL.bat
     · 会自动在 Steam 库里找游戏目录
     · 找不到时会让你粘贴游戏目录 (含 Gamble With Your Friends.exe 的文件夹)
  4. 看到 "安装完成!" 即可, 然后从 Steam 正常启动游戏
  5. 若提示没有权限: 右键 INSTALL.bat -> 以管理员身份运行

  (文件名用英文是为了避免中文名在不同解压工具里乱码, 内容都是中文)

【卸载】
  双击  UNINSTALL.bat
  (删除 DLL, 并清掉写进游戏清单的两条登记; 不会动存档)

【热键】
  F8    显示 / 隐藏悬浮窗
  F9    设置: 透明度 / 字体大小 / 面板宽度 / 识别距离 / 是否显示预测
  F10   把场景里所有游戏机的类型、距离、识别结果写进日志 (排查用)
  鼠标拖动面板标题栏可移动 (鼠标未锁定时);
  Ctrl+方向键 微调位置, Ctrl+PgUp/PgDn 调字号, Ctrl+Insert/Delete 调透明度

【会修改哪些文件】
  <游戏>_Data\Managed\GwyfOddsOverlay.dll       新增
  <游戏>_Data\ScriptingAssemblies.json          追加一行程序集登记
  <游戏>_Data\RuntimeInitializeOnLoads.json     追加一条启动钩子
  <游戏>\GwyfOddsOverlay.log                    运行时日志
  <游戏>\GWYF-OddsMod-Backup\                   原始清单备份
  不会碰存档, 不会改 Assembly-CSharp.dll

【注意事项】
  · 预测只有房主 (主机) 有效: 游戏随机种子没有同步给客户端,
    加入别人房间时会显示 "需房主"。
  · Steam 里 "验证游戏文件完整性" 会移除 mod, 需要重新跑 INSTALL.bat。
  · 杀软可能对 .ps1/.bat 报可疑; 它们都是纯文本, 可用记事本打开检查。
  · 建议先自己开一局单人测试。

【常见问题】
  Q: 面板不出现?
  A: 确认在赌场场景、离机器 6 米内并正对它; 按 F8 确认没被隐藏;
     F9 里把 "识别距离" 调大; 按 F10 后看 GwyfOddsOverlay.log。

  Q: 显示 "n/a" 或 "该游戏机暂未支持"?
  A: 通常说明游戏版本不同导致字段读取失败。
     把 GwyfOddsOverlay.log 里的 [diag] 段发出来即可定位。

  Q: 预测显示 "校准中"?
  A: 轮盘要先转一局自动校准落点模型, 之后写入配置, 以后不用再校准。
     配置: <游戏>_Data\Managed\GwyfOddsOverlay.cfg.json 的 rouletteModel 字段。

  Q: 游戏起不来了?
  A: 双击 UNINSTALL.bat; 或在 Steam 里验证游戏文件完整性。

【目录结构】
  INSTALL.bat / UNINSTALL.bat   一键安装 / 卸载
  install.ps1                   实际执行脚本 (可读)
  mod\GwyfOddsOverlay.dll       mod 本体
  MANUAL.md                     完整使用说明
  ANALYSIS.md                   17 个赌场小游戏的概率分析
  src\                          源码 (可选, 想改的人才需要)
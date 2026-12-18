// MainForm.ModRepo.Desc.cs - 每个 mod 的一句话说明
//
// 按文件名关键字匹配。用户往仓库里加新 mod 时匹配不到，就显示"未收录说明"，
// 不影响部署。
//
// 这些说明是从包内容 + 文件名推出来的：
//   * 打开过 2312内置修改器汉化.zip，里面是 profileforge_offline.wotmod
//   * [YK] 系列看了解压后的 .wotmod 名和"使用说明.txt"
//   * offhangar2-* 的三个对照了 OH2 config.json 里的注释

using System;

namespace Oh2Launcher
{
    public partial class MainForm
    {

        /// <summary>只要说明部分（作者单独一行显示）。</summary>
        static string DescribeModText(string fileName)
        {
            ModMeta meta = FindModMeta(fileName);
            if (meta != null && meta.Desc.Length > 0) return meta.Desc;
            string d = DescribeMod(fileName);
            int p = d.IndexOf("（作者：");
            if (p > 0) d = d.Substring(0, p);
            return d;
        }
        static string DescribeMod(string fileName)
        {
            string n = (fileName ?? "").ToLowerInvariant();

            // 先查 mod说明.txt（外置，用户可自己改）
            ModMeta meta = FindModMeta(fileName);
            if (meta != null && meta.Desc.Length > 0)
            {
                if (meta.Author.Length > 0) return meta.Desc + "（作者：" + meta.Author + "）";
                return meta.Desc;
            }

            // ---- 准星样式包 ----
            if (n.Contains("准星"))
            {
                if (n.Contains("战锤")) return "战锤风格准星，含接口库/样式/街机/狙击四个包；装之前会自动卸掉别的准星。";
                if (n.Contains("实心")) return "实心半透明（蓝）准星，含接口库/样式/街机/狙击/火炮；装之前会自动卸掉别的准星。";
                if (n.Contains("半透明")) return "半透明（圆形）准星，含接口库/样式/街机/狙击；装之前会自动卸掉别的准星。";
                return "准星样式包，含接口库/样式/街机/狙击等；装之前会自动卸掉别的准星。";
            }

            // ---- 修改器 / 存档 ----
            if (n.Contains("内置修改器") || n.Contains("profileforge") || n.Contains("存档修改器"))
                return "存档修改器：直接改银币、金币、经验和车辆（汉化版）";

            // ---- 任务结算修复（作者原版 mod）----
            if (n.Contains("claimed_fix") || n.Contains("任务奖励崩溃"))
                return "修复个人任务发奖崩溃（存档里 claimed 被存成 list 导致奖励拿不到）";
            if (n.Contains("spg11_settle") || n.Contains("火炮任务结算"))
                return "修复 SPG-11 任务永不结算（离线缺 multiStunEvent 的关系节点）";

            // ---- 接管队友 AI ----
            if (n.Contains("控制机器人") || n.Contains("控制队友") || n.Contains("controlbot"))
                return "接管队友 AI：接管后能正常移动、持续开火（含消耗品快照与倒车转向修复）";

            // ---- 准星（同一时间只能装一个）----
            if (n.Contains("准星")) return "准星替换包：同一时间只能装一个准星，部署这个会自动卸载其他准星";
            // ---- 图标 ----
            if (n.Contains("icons_andre") || n.Contains("图标"))
                return "车辆图标包：修正图标上等级显示错误的问题";

            // ---- OH2 自带修复 ----
            if (n.Contains("rocket-fix") || n.Contains("火箭"))
                return "修复火箭加速车（Rocket）在离线对局里的异常行为";
            if (n.Contains("skinrestore") || n.Contains("涂装"))
                return "还原 3D 涂装：让车库和战斗里正常显示已购买的样式";

            // ---- [YK] 系列 ----
            if (n.Contains("溜车") || n.Contains("溜坡"))
                return "修复 8.5 版车辆停稳后自己溜坡、滑动的毛病";
            if (n.Contains("乘员转职") || n.Contains("再训练"))
                return "解锁乘员转职和换车再训练（原版这两项被锁）";
            if (n.Contains("商店价格") || n.Contains("配件升级"))
                return "修正商店显示价与实际扣款不一致，修复赏金/试验型配件升级";
            if (n.Contains("双倍弹药") || n.Contains("两倍弹药"))
                return "进战场时携带弹药翻倍，缓解打人机弹药不够用";
            if (n.Contains("自定义任务"))
                return "新增一批自定义任务，奖励数量和内容可配置";

            // ---- 语音 ----
            if (n.Contains("语音"))
                return "补齐 2.3 版中国系乘员的缺失语音";

            // ---- 狗牌 ----
            if (n.Contains("dogtag") || n.Contains("狗牌"))
                return "狗牌系统：可定制/动画军用识别牌，战斗内击杀与被击杀提示，数值读真实档案";

            // ---- 草丛隐蔽 ----
            if (n.Contains("草丛") || n.Contains("bushcamo"))
                return "加强草丛隐蔽效果，附带强度配置文件（可自行调整）";

            return "（未收录说明，可自行判断是否部署）";
        }
    }
}

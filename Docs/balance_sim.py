"""
《硬核行动》30 秒输出对比：纯平砍  vs  完美格挡 + 平砍

所有参数取自工程实际序列化值（2026-11-02 核对）：
  Player.prefab : damage=10, basicAttackScale.phyiscal=1, poiseDamage=12
                  暴击率 0 → 无暴击；元素伤害 0 → 无元素
  动作时长（CurrentStateTrigger 时刻，即状态真正退出点）：
      basicAttack_1  0.571s  命中 0.357s
      basicAttack_2  0.250s  命中 0.083s
      basicAttack_3  0.571s  命中 0.143s
      连段之间 EnterAttackStateWithDelay = 1 帧 (1/60s)
  Entity_Guard  : 完美格挡 削韧 30、自身不受伤、倍率 +0.25（上限 +1.00）
                  反击动画 counterAttack_performed 0.214s（期间不能攻击）
  Entity_Poise  : 基础倍率 2.0，上限 3.0；结算后倍率加成清零
"""

HIT_DAMAGE = 11.0   # 实测：基础 10 + 起始木剑 1
POISE_PER_HIT = 12.0

# (状态持续, 命中时刻)
COMBO = [(0.571, 0.357), (0.250, 0.083), (0.571, 0.143)]
INTER_ATTACK = 1.0 / 60.0

PARRY_POISE = 30.0
PARRY_BONUS = 0.25
PARRY_BONUS_MAX = 1.0
RIPOSTE_TIME = 0.214          # 反击动画占用的时间
BLOCK_ANTICIPATION = 0.086    # 提前量（格挡窗口 0.15s 的一半）

BASE_MULT = 2.0
MAX_MULT = 3.0


class Enemy:
    def __init__(self, name, hp, poise, exhaust, cap, immunity, regen_delay=3.0, regen=4.0):
        self.name = name
        self.max_hp = hp
        self.hp = hp
        self.max_poise = poise
        self.poise = poise
        self.exhaust = exhaust
        self.cap = cap
        self.immunity = immunity
        self.regen_delay = regen_delay
        self.regen = regen

        self.state = "stable"      # stable | exhausted | immune
        self.timer = 0.0
        self.bank = 0.0
        self.lock_mult = BASE_MULT
        self.regen_timer = 0.0
        self.broken_times = 0
        self.settled_total = 0.0
        self.output = 0.0          # 累计输出（不受剩余血量截断，用于木桩对比）
        self.bank_peak = 0.0
        self.cap_hits = 0
        self.parry_count = 0
        self.riposte_total = 0.0
        self.kill_time = None

    def tick(self, dt):
        if self.state == "exhausted":
            self.timer -= dt
            if self.timer <= 0:
                raw = self.bank * self.lock_mult
                cap = self.max_hp * self.cap if self.cap > 0 else 1e18
                final = min(raw, cap)
                if raw > cap:
                    self.cap_hits += 1
                self.settled_total += final
                self.output += final
                self.hp -= final
                self.bank = 0.0
                self.poise = self.max_poise
                self.state = "immune"
                self.timer = self.immunity
        elif self.state == "immune":
            self.timer -= dt
            if self.timer <= 0:
                self.state = "stable"
                self.regen_timer = 0.0
        else:
            if self.poise < self.max_poise:
                self.regen_timer += dt
                if self.regen_timer >= self.regen_delay:
                    self.poise = min(self.max_poise, self.poise + self.regen * dt)

    def take_hit(self, amount):
        self.output += amount
        if self.state == "exhausted":
            self.bank += amount
            self.bank_peak = max(self.bank_peak, self.bank)
        else:
            self.hp -= amount

    def hit_poise(self, amount, bonus):
        """返回是否触发破韧"""
        if self.state != "stable":
            return False
        self.poise -= amount
        self.regen_timer = 0.0
        if self.poise > 0:
            return False
        self.lock_mult = min(BASE_MULT + bonus, MAX_MULT)
        self.state = "exhausted"
        self.timer = self.exhaust
        self.bank = 0.0
        self.poise = 0.0
        self.broken_times += 1
        return True


def simulate(enemy, duration=30.0, parry_interval=None, parry_cost=None,
             riposte_flat=0.0, riposte_poise_scale=0.0, verbose=False):
    """parry_interval=None → 纯平砍；否则每次间隔该秒数完美格挡一次"""
    t = 0.0
    dt = 0.001
    bonus = 0.0

    # 生成攻击时间轴（命中时刻）
    hits = []
    ct = 0.0
    idx = 0
    while ct < duration + 2.0:
        dur, hit_at = COMBO[idx % 3]
        hits.append(ct + hit_at)
        ct += dur + INTER_ATTACK
        idx += 1

    next_parry = parry_interval if parry_interval else None
    pause_until = 0.0
    hi = 0
    log = []
    last_parry = -99.0

    while t < duration:
        enemy.tick(dt)
        if enemy.hp <= 0 and enemy.kill_time is None:
            enemy.kill_time = round(t, 2)

        # 到点就打
        while hi < len(hits) and hits[hi] <= t:
            if t >= pause_until:
                if enemy.hp > 0:
                    enemy.take_hit(HIT_DAMAGE)
                    if enemy.hit_poise(POISE_PER_HIT, bonus):
                        if bonus > 0:
                            log.append((round(t, 2), "BREAK", round(bonus, 2), round(enemy.lock_mult, 2)))
                        bonus = 0.0
            hi += 1

        # 完美格挡：只要敌人处于可格挡状态、且离上次格挡够久，就弹
        if (next_parry is not None and t >= pause_until and enemy.hp > 0
                and enemy.state == "stable" and t - last_parry >= parry_interval):
            if enemy.hit_poise(PARRY_POISE, bonus):
                if bonus > 0:
                    log.append((round(t, 2), "BREAK-BY-PARRY", round(bonus, 2), round(enemy.lock_mult, 2)))
                bonus = 0.0
            bonus = min(bonus + PARRY_BONUS, PARRY_BONUS_MAX)
            # 反击伤害：固定值 + 按目标韧性缩放（不受结算上限约束）
            riposte = riposte_flat + riposte_poise_scale * enemy.max_poise
            if riposte > 0 and enemy.hp > 0:
                enemy.take_hit(riposte)
                enemy.riposte_total += riposte
            pause_until = t + RIPOSTE_TIME + BLOCK_ANTICIPATION
            # 把后续命中整体推后
            shift = RIPOSTE_TIME + BLOCK_ANTICIPATION
            for i in range(hi, len(hits)):
                if hits[i] > t:
                    hits[i] += shift
            last_parry = t
            enemy.parry_count += 1
            log.append((round(t, 2), "PARRY", round(bonus, 2), round(enemy.lock_mult, 2)))

        t += dt

    dealt = enemy.max_hp - max(enemy.hp, 0)
    return {
        "name": enemy.name,
        "dealt": dealt,
        "output": enemy.output,
        "kill_time": enemy.kill_time,
        "hp_left": max(enemy.hp, 0),
        "breaks": enemy.broken_times,
        "settled": enemy.settled_total,
        "bank_peak": enemy.bank_peak,
        "cap_hits": enemy.cap_hits,
        "parries": enemy.parry_count,
        "riposte_total": enemy.riposte_total,
        "log": log,
    }


def run(name, parry_interval=3.0, riposte_flat=0.0, riposte_poise_scale=0.0, **kw):
    """木桩对比（血量拉满，跑满 30 秒）+ 真实血量下的击杀时间"""
    dummy = dict(kw)
    dummy["hp"] = 1e9
    kw2 = dict(riposte_flat=riposte_flat, riposte_poise_scale=riposte_poise_scale)

    a = simulate(Enemy("spam", **dummy), duration=30.0)
    b = simulate(Enemy("parry", **dummy), duration=30.0,
                 parry_interval=parry_interval, parry_cost=0.3, **kw2)

    a_real = simulate(Enemy("spam", **kw), duration=120.0)
    b_real = simulate(Enemy("parry", **kw), duration=120.0,
                      parry_interval=parry_interval, parry_cost=0.3, **kw2)

    ratio = b["output"] / a["output"] if a["output"] > 0 else 0
    return a, b, ratio, a_real, b_real


PROFILES = {
    "小怪 Skeleton":    dict(hp=25,  poise=40,  exhaust=3.0, cap=0.0,  immunity=1.5),
    "精英 Bone Warden": dict(hp=150, poise=90,  exhaust=5.0, cap=0.5,  immunity=2.5),
    "Boss Sovereign":   dict(hp=300, poise=120, exhaust=6.0, cap=1/3,  immunity=3.0),
}


def table(title, flat, scale, show_ttk=False):
    print()
    print("=" * 92)
    print(f"【{title}】反击伤害 = {flat:g} + 最大韧性 × {scale:g}")
    print("=" * 92)
    header = f"{'目标档案':<20}{'纯平砍':>10}{'格挡+平砍':>12}{'比值':>8}{'达标':>7}"
    if show_ttk:
        header += f"{'击杀(砍/格)':>16}"
    print(header)
    out = {}
    for n, p in PROFILES.items():
        a, b, r, ar, br = run(n, riposte_flat=flat, riposte_poise_scale=scale, **p)
        ok = "✓" if r >= 1.5 else "✗"
        line = f"{n:<20}{a['output']:>10.0f}{b['output']:>12.0f}{r:>8.2f}{ok:>7}"
        if show_ttk:
            line += f"{str(ar['kill_time'])+' / '+str(br['kill_time']):>16}"
        print(line)
        out[n] = (a["output"], b["output"], r, ar["kill_time"], br["kill_time"])
    return out


if __name__ == "__main__":
    table("现状：反击无伤害", 0.0, 0.0, show_ttk=True)

    print()
    print("#" * 100)
    print("# 节奏敏感性：不同「完美格挡间隔」下的比值（格挡次数越少越吃亏）")
    print("#" * 100)
    cands = [("40 + 韧性×0.35", 40, 0.35), ("50 平坦", 50, 0.0), ("30 + 韧性×0.5", 30, 0.5)]
    for label, flat, scale in cands:
        print(f"\n-- {label}")
        print(f"{'间隔':>6}{'小怪':>8}{'精英':>8}{'Boss':>8}")
        for interval in (2.5, 3.0, 3.5, 4.0):
            row = []
            for n, p in PROFILES.items():
                a, b, r, ar, br = run(n, parry_interval=interval,
                                       riposte_flat=flat, riposte_poise_scale=scale, **p)
                row.append(r)
            print(f"{interval:>6.1f}{row[0]:>8.2f}{row[1]:>8.2f}{row[2]:>8.2f}")





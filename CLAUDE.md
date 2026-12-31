# OIIA 貓 Boss 戰（Unity 原型）

## 專案目標

- 一場可獨立遊玩的 Boss 戰：玩家操作刀盾狗，在半徑 12 m 的圓形競技場挑戰兩階段的 OIIA 貓，目標通關時間 4–5 分鐘。
- 用途是先驗證戰鬥系統、Boss AI 框架與過場演出流程，之後接回關卡挑戰制的主遊戲；所以系統之間要好拆。
- T35 起做第二隻 Boss「狂戰貓」（讀架式、躲大招、抓硬直的持刀貓，兩階段加終結技「墜月」），規格與任務在 `docs/boss-berserker-cat.md`。
- T17 起接上主遊戲的外圍：休息區（Hub）、存檔、角色切換、數值管線、裝備、技能樹、任務，規格在 `docs/hub-progression.md`。
- 美術改造（把佔位幾何換成低面數正式模型）的計畫與風格規範在 `docs/Art/ART_STYLE.md`，角色的部件與掛點接口在 `docs/Art/CHARACTER_INTERFACE.md`，角色草稿在 `Art/草圖/`；做任何模型、材質、光照之前先讀。
- **規格以 `docs/boss-oiia.md`（Boss 戰）、`docs/hub-progression.md`（休息區與成長系統）與 `docs/boss-berserker-cat.md`（狂戰貓，T35 起）為準。** 數值、招式、分鏡都照企劃書做；發現企劃書與程式衝突，或企劃書沒寫清楚時，先問，不要自行改規格。

## 環境

- Unity 6000.3.25f1、URP 17.3（`Assets/Settings/PC_RPAsset`）
- Input System 1.20：使用 Project-wide Actions `Assets/InputSystem_Actions.inputactions` 的 `Player` map，不用舊版 Input Manager
- Cinemachine 3.1：namespace 是 `Unity.Cinemachine`，元件是 `CinemachineCamera`（不是 2.x 的 `CinemachineVirtualCamera`）
- Timeline 1.8
- 場景：`Assets/Scenes/Title.unity`（標題畫面，Build Settings 第 0 個，T33 起取代 Boot：選存檔欄位後由 `SceneFlow.EnterProfile` 分流，序章沒完成就進 Prologue、否則進 Hub）、`Assets/Scenes/Hub.unity`（休息區，第 1 個）、`Assets/Scenes/BossArena.unity`（Boss 戰，第 2 個）、`Assets/Scenes/Prologue.unity`（序章，第 3 個）、`Assets/Scenes/BerserkerCatArena.unity`（狂戰貓，第 4 個，T35；Dec 3 起是熔岩山頂）；之間都靠 Progression 的 SceneFlow 換場景。編輯器裡直接在 Hub、BossArena、Prologue 或 BerserkerCatArena 按 Play 就從那個場景開始（用上次的存檔欄位，不分流）
- 單位：距離為公尺、時間為秒、角度為度。俯視角度 0 = 北（+Z），順時針遞增；玩家從南側（180°）進場，Boss 在場地中心。

## 資料夾

| 路徑 | 用途 |
| --- | --- |
| `Assets/Scripts/Battle` | 最上層的流程指揮（開發者工具的入口介面 IBattleDebugTarget 也在這層，BattleManager 與序章的 PrologueCutsceneFlow 各自實作）：BattleManager（OIIA 貓與狂戰貓共用的戰鬥流程狀態機 Intro → Phase1 → Transition → Phase2 → Ultimate → Berserk → Victory／Defeat），指揮 Boss、玩家與演出（播轉階段演出、結束時呼叫 `BossController.CompleteTransition`、換階段改音樂速度；勝利時慢動作與音樂淡出、送 `OnBattleResult`、`Retry` 重新載入場景；ESC 選單暫停時鎖住玩家與鏡頭、放開游標；Awake 時把難度修正交給玩家與 Boss；ESC 選單秘技的解鎖記在 BattleSession）；BattleSettings（勝敗節奏）；序章（T25–T30）：教學 TutorialDirector／TutorialData／TutorialStepData（每句台詞的動作與鏡頭）、大樹守衛的流程 GuardianPhaseController／GuardianPhaseTwo／GuardianSummonController／GuardianBattleData、結局 PrologueOutcome、演出協調 PrologueCutsceneFlow（開場、登場、轉階段、擊倒、勝利）、教學角色的玩家綁定 PrologueActorBinding；狂戰貓場景的掉進虛空 VoidFallHandler／VoidFallData（Dec 3） |
| `Assets/Scripts/Core` | 跨系統共用（最底層，不引用其他系統）：遊戲文字（Dec 8：GameText 讀 JSON、資料欄位用的 LocText、語言清單 GameTextManifest）、預兆分類色 TelegraphPaletteData、BattleSession（這次執行每隻 Boss 的挑戰次數、「看過開場」「看過轉階段」（T45 起都依 Boss id）、「秘技解鎖了開發者模式開關」與 T44 的「重試從第幾個階段開始」）、事件、傷害系統（DamageInfo、Hitbox、Hurtbox、IDamageable；T38 的受擊反應等級 HitReaction 與被壓制的介面 IPinnable）、畫面停頓（HitStop；T39 起可以停頓後接慢動作，攻擊用 DamageInfo.hitStop〔HitStopSpec〕要求被打方播）、音效（Dec 9：音效 ID SoundId、音效對照表 SoundTable〔`Assets/Audio/Resources/SoundTable.asset`〕、場景的循環環境音 SoundLoop）、AudioManager（用音效 ID 播：`Play`〔2D〕、`Play3D`〔一小池 3D 音效，只給狂戰貓的鈴鐺用〕、`PlayUi`、`PlayMusic`；戰鬥音樂 battleMusic 與變速；Dec 3 起環境音 `ambientSources` 吃音效音量，熔岩山頂的雨聲）、競技場（ArenaData、ArenaGenerator、天色 ArenaAtmosphere／AtmosphereData）、LockOnTarget、可處決目標（ExecutionTarget）、打擊回饋的資料與播放（CombatFeedbackData、FeedbackEmitter：音效＋Cinemachine Impulse 鏡頭震動；Core 只有這裡用到 Unity.Cinemachine）、玩家設定（GameOptions／GameOptionsData：音量、開發者模式、改鍵、難度，存 PlayerPrefs）、難度（Difficulty、DifficultyData／DifficultyModifiers：簡單模式的修正值）、暫停（GamePause：timeScale 0、音效暫停）、GPU Instancing 散佈（InstancedScatter：序章的草叢，純視覺）；熔岩山頂（Dec 3）：佈景與天色的數值 LavaSummitData（只給 Builder 讀）、遠處的雷雨閃電 StormLightning／StormWeatherData、熔岩的發光脈動 GlowPulse、跟著主鏡頭的雨 FollowPosition |
| `Assets/Scripts/Player` | PlayerController、PlayerAttack、PlayerHealth、PlayerStamina、PlayerStats 定義、DaoDunDogAnimator（T21 起有營火的坐姿 `SetSitting`）、角色 prefab 根物件的 PlayerRig（公開玩家元件、鏡頭跟隨點、臉部錨點）、接收玩家的介面 IPlayerBinding、打擊回饋（PlayerFeedback：揮刀、命中、格擋、盾反、受擊等的音效與震動）；投擲物（Dec 4）：PlayerThrow（次數、冷卻、休息區補滿、出手）與數值 ThrowableData |
| `Assets/Scripts/Progression` | 跨場景的進度與流程：SceneFlow（換場景、黑幕淡出淡入；T33 起 `EnterProfile` 是選好存檔欄位後的分流、`ReturnToTitle` 回標題畫面）、SceneFlowData、休息區與序章共用的輸入鎖仲裁 InputLockArbiter、PlayerSpawner（生成玩家角色、依這次的出生點擺位置、交給 IPlayerBinding）；角色與數值管線（T19）：CharacterDefinition、CharacterRoster、GameDatabase（id 換回資產）、StatModifier／PlayerStatId、PlayerEffect／PlayerEffectBehaviour、PlayerLoadout；裝備（T22）：EquipmentSlotType、EquipmentData、EquipmentLoadout（存檔的穿戴 → 數值管線的「equipment」來源）、效果 ParryHealEffect／ParryHealBehaviour（盾反回血）、ThrowableEffect／ThrowableBehaviour（投擲物，Dec 4）；技能樹（T23）：SkillTreeData（節點 SkillNode）、SkillTreeLoadout（學習與重置的規則、節點狀態 SkillNodeState、已學節點 → 數值管線的「skills」來源）；任務與獎勵（T24）：RewardData（RewardKind：技能點／裝備／角色）、BossDefinition（Boss 的 id、場景、首通獎勵、傳送門說明）、QuestData（對白、目標 QuestObjective、獎勵、前置；狀態 QuestState）、ProgressRecorder（static、沒有狀態：擊敗與首通、任務狀態、接任務與回報、發獎勵） |
| `Assets/Scripts/Hub` | 休息區（T20）：HubManager（自由走動／介面開著、站點鏡頭、輸入鎖定、秘技解鎖）、站點 Interactable（站點種類 HubStationKind、站位點、站點鏡頭）與傳送門 Portal（子類別，T24 起挑戰清單 `OnBossesChanged` 讀 GameDatabase.bosses、`Depart(boss)` 換到那隻 Boss 的場景）、InteractionScanner（範圍內最近的站點）、版面 HubLayoutData、天色 HubAtmosphere／HubAtmosphereData、營火光閃爍 FireFlicker、營火模型的火焰片閃爍 FlameFlicker（美術 Phase 6）、旋轉 Spin、靶場的稻草人與箭靶 RangeTarget（Dec 4）、營火的拍照模式 PhotoMode／PhotoModeData（Dec 4）、功能引導 HubGuide／HubGuideData 與地上的光點路徑 GuideTrail（Dec 11）、後院的雞 ChickenFlock（Dec 23）；營火 Campfire（T21，子類別：坐下、角色清單 `OnCharactersChanged`、`SelectCharacter` 換角色）；營火的技能樹（T23：`OnSkillTreeChanged`、`Learn`、`ResetSkills`、`PreviewNode` 數值差異、`DebugGiveSkillPoints`）；鐵匠鋪 Blacksmith（T22，子類別：`OnViewChanged`、`Toggle`／`Unequip` 換裝、`PreviewItem`／`PreviewUnequip` 數值差異、`DebugUnlockAll`）；村長 VillageChief（外觀動作 VillageChiefPoser，Dec 23；T24，子類別：對話 `OnDialogue`、頭上標記 `OnMarkerChanged`、`Accept` 接任務、開場劇情 `BeginIntro` 走過來）與劇情資料 HubStoryData |
| `Assets/Scripts/Title` | 標題畫面（T32、T33）：TitleManager（存檔欄位的摘要、新遊戲、載入、刪除、退出遊戲；換場景交給 SceneFlow）、背景 TitleBackdrop（讓只有外觀的刀盾狗坐在營火前）、構圖 TitleLayoutData（TitleBuilder 讀：營火站點鏡頭的位移與轉向、佈景的視野裁切） |
| `Assets/Scripts/Camera` | CameraController（Cinemachine 第三人稱與鎖定鏡頭；鎖定哪個目標由 PlayerController 決定，鏡頭訂閱 `OnLockTargetChanged`；T45 起有依來源登記、淡入淡出的構圖偏移 `SetFraming`／`ClearFraming`，偏移是 CameraFraming：距離、俯仰、看的點高度，Dec 4 起加軌道升高 riseHeight；Dec 3 起掉進虛空的目送 `BeginWatch`／`HoldWatch`／`EndWatch`） |
| `Assets/Scripts/Boss` | BossController 狀態機與選招、BossHealth、失衡值／頭暈／處決（BossStagger）、BossMove 基底類別、BossStats／BossMoveData／BossPhaseData 定義、預兆閃光（BossTelegraphFlash）、OIIA 貓的程序化姿勢（OiiaCatPoser，換腳 OiiaCatFeet；兩隻貓共用的彈簧 PoseSpring）、照骨頭擋住玩家的身體 BossBodyBlocker、連招選招 OiiaCatMoveSelector 與規則 OiiaCatComboData（Dec 26）、命中火花（BossHitFeedback，Boss 打到玩家）、受擊反饋（BossDamageFeedback，玩家打到 Boss：火花、閃白、後仰、傷害數字）、頭暈星星（BossStunVisual）、強化階段外觀（BossPhaseVisual：紅色電光與殘影）、幻影分身的幻影（BossPhantom，一擊即碎）、招式衝擊與預兆的音效與震動（BossImpactFeedback，訂閱 `OnMoveTelegraph`／`OnMoveImpact`）；序章：菊花 DaisyMentor（DaisyMentorVisual、DaisyMentorData，說話的動作 DaisyGesture）、小樹精 TrainingSapling（TrainingSaplingVisual、TrainingSaplingData，示範甩枝 Demonstrate、表情 SaplingGesture）、教學角色回饋 TeachingActorFeedback、守衛外觀 GuardianPoser／GuardianFullPowerVisual、命中火花的來源介面 IHitReportSource；狂戰貓（T36）：程序化姿勢 BerserkerCatPoser（架式 BerserkerCatStance、動作 BerserkerCatAction、尾巴 BerserkerCatTail、一組姿勢 BerserkerCatPose、彈簧與腳步 BerserkerCatMotion）、尺寸與鎖定構圖 BerserkerCatData、受擊與頭暈姿勢的共用介面 IBossReactionPoser（OiiaCatPoser 也實作）；可替換的選招介面 IBossMoveSelector（T37）與狂戰貓的架式選招 BerserkerCatMoveSelector（T39 起含派生）、架式表 BerserkerCatStanceData、招式資料基底 BerserkerCatMoveData（T39：傷害倍率、失衡值、派生欄位）、中文名稱 BerserkerCatText；T39 的揮刀姿勢 BerserkerCatMovePose；T40 的刀柄鈴鐺 BerserkerCatBell（3D 音效）、擲刃丟到場上的刀 BerserkerCatFieldSword、瞬刃劍氣的殘影 BerserkerCatAfterimage；T42 的可替換失衡規則介面 IBossImbalanceRule 與狂戰貓的失衡規則 BerserkerCatImbalanceRule；T43 的第二階段外觀與轉階段動作 BerserkerCatTransition；T44 的終結技墜月：觸發與流程 BerserkerCatFinisher（演出提示點 BerserkerCatFinisherCue）、岩板 BerserkerCatSlab、刀月 BerserkerCatMoon；T45 的登場動作 BerserkerCatIntro 與低沉呼嚕 BerserkerCatPurr |
| `Assets/Scripts/Boss/Moves` | 每招一個 BossMove 子類別；招式特有的數值寫成 BossMoveData 的子類別放在同一個資料夾；PounceRunner 是一次飛撲（扭屁股飛撲與幻影分身共用）；OIIA 貓連招那一批新招的基底 OiiaCatMove 與 TailSweep／HeadButt／Hairball／BackHop／SpinClaw／Afterimage（Move／Data，Dec 26）；狂戰貓招式的基底 BerserkerCatMove 與 T37 的假招式 BerserkerCatPlaceholderMove／BerserkerCatPlaceholderData；T39 的持刀招式：一刀的基底 BerserkerCatSwordMove／BerserkerCatSwordData（反手斬直接用）、斜砍 BerserkerCatSlashMove／Data、上斬 BerserkerCatUpswingMove／Data、水平斬 BerserkerCatHorizontalSlashMove／Data、架刀 BerserkerCatGuardMove／Data；T40：跳斬 BerserkerCatJumpSlashMove／Data、擲刃 BerserkerCatSwordThrowMove／Data、拔刃斬 BerserkerCatDrawSlashMove／Data、瞬刃劍氣 BerserkerCatBladeWaveMove／Data；T41：貓爪連擊 BerserkerCatClawComboMove／Data、飛撲壓制 BerserkerCatPounceMove／Data；T42：怒吼 BerserkerCatRoarMove／Data；T43（第二階段）：回旋擲刃 BerserkerCatBoomerangMove／Data、狂嵐旋斬 BerserkerCatWhirlwindMove／Data；T44：墜月的升月到落回中央 BerserkerCatMoonfallMove／Data（歸位用怒吼的類別、三裂用跳斬的類別） |
| `Assets/Scripts/Hazards` | 場上判定物件（Hazard 基底、衝擊波 ShockwaveRing、落雷 LightningStrike、龍捲風 TornadoVortex、大迴旋的全場判定 GrandSpinField 與安全區 SafeZone、OIIA 貓吐的毛球 HairballShot）、地面範圍提示（GroundTelegraph，URP Decal）、場地中央的魔法陣（MagicCircle，URP Decal，出現進度／脈動／顏色／半徑、幻影分身的閃爍、大迴旋安全區的符文熄滅）、一次性特效（TimedFx、傷害數字 DamageNumber）、佔位電光（ElectricArcs，Boss 身上與轉階段的場地邊緣共用）；序章守衛的範圍攻擊 AreaStrike（AttackArea、AttackAreaFx）；玩家丟出去的投擲物 ThrownProjectile（Dec 4） |
| `Assets/Scripts/Cutscene` | 演出的音效軌 SoundCueTrack 與音效 ID 片段 SoundCueClip（Dec 9）、CutsceneDirector（播一段演出的 Timeline、鎖輸入、長按跳過、字卡事件；開場與轉階段各一個物件）、CutsceneStage（轉階段時依玩家位置擺演出鏡頭）、IntroCutsceneSettings、Timeline 自訂 Track／Clip（CurveClip 加 CurveTrack／StormTrack／BossSpinTrack／MagicCircleTrack／ElectricArcsTrack、ActorWalk、ActorPush、BossActor、CameraMove、MusicCue、CutsceneEventMarker）、演出物件（ScreenFlash、IntroLightning、SmokePuffs、CameraShaker、ExpandingRing）；序章聖地的氣氛 GroveAmbience（Dec 23）；狂戰貓轉階段演出的舞台 BerserkerCatTransitionStage（T43）、墜月的場地轉暗 BerserkerCatFinisherStage（T44）、登場的舞台 BerserkerCatIntroStage 與戰鬥中的鏡頭重點 BerserkerCatCameraCues／BerserkerCatCameraData（T45）；序章：Timeline 表現接收者 PrologueCinematicStage、PrologueCutsceneData、提示點 CutsceneCueMarker（CutsceneCue enum）、教學對白鏡頭 TutorialStage／TutorialStagingData；OIIA 貓大迴旋的舞台 GrandSpinStage（天空漩渦、落葉、紅光、鏡頭）與大字 SpinLetters（Dec 26） |
| `Assets/Scripts/UI` | 只訂閱事件（uGUI）：場景固定文字的 LocalizedText（Dec 8）、BattleUI（HUD 何時出現、Boss 血條滑入）、PlayerHudUI（左下血條、耐力、骨頭）、BossHudUI（下方置中 Boss 名稱、血條與刻度、失衡條、頭暈倒數）、LockOnMarkerUI、處決標記（ExecutionMarkerUI）、BattleResultUI（勝敗畫面與重試按鈕；勝利、戰敗各一組文字）、ResourceBar（量條與延遲扣血，置中模式給頭暈倒數）、BattleUIData；開場的字卡（TitleCardUI）、跳過提示（SkipPromptUI，開場與轉階段共用）；ESC 選單（PauseMenuUI：含難度頁與解鎖開發者模式的秘技；改鍵頁 KeyBindingPageUI／KeyBindingRowUI、PauseMenuData）、按鍵顯示名稱（InputNameData、BindingText）、按鍵提示顯示鍵鼠還是手把（InputHintDevice，放在 GameOptions 物件上）；休息區（T20）的互動提示（InteractionPromptUI）、傳送門的挑戰清單（HubStationUI，T24 起只剩傳送門）（T34 起列上的鎖 PortalLockUI）、村長的對話框（DialogueUI，T24）與頭上的「!」「?」（QuestMarkerUI，T24）、營火面板（CampfireUI，T21：「角色」「技能樹」頁；T23 的技能樹頁與一個節點 SkillNodeCellUI）、鐵匠鋪面板（BlacksmithUI 與一格的 EquipmentCellUI，T22）、HubUIData；序章：操作提示 TutorialHudUI／TutorialUIData（「2 / 7　啃骨頭」進度）、小樹精頭上的量條 TrainingSaplingHudUI、守衛 HUD GuardianBattleUI／GuardianPhaseFeedbackUI；村長的任務選項轉接 HubDialogueUI；標題畫面（T32、T33）：TitleMenuUI（遊戲名、主選單、存檔欄位面板、刪除確認）與 TitleUIData；投擲物的 HUD ThrowableHudUI（Dec 4）；營火拍照模式的按鈕與按鍵說明 PhotoModeUI（Dec 4）；功能引導按鈕上的黃色「!」GuideBadgeUI（Dec 11） |
| `Assets/Scripts/Debug` | 任何 Boss 戰共用的開發者工具（按鍵表見下方「開發者工具」）：Debug 快捷鍵 F1–F7 與右上角的 Boss 面板（BossDebugTools，流程相關的鍵交給 `Battle/IBattleDebugTarget`）、平衡面板（BalanceDebugPanel，F12：執行期覆寫 SO 數值、計時與統計，見下方「平衡面板」）、左上角的玩家狀態（PlayerDebugOverlay）、序章專屬的 F8–F11 與跳關面板（PrologueDebugTools）、開發者模式開關（DeveloperMode：每個場景一個，開關這個場景的所有 Debug 工具，實作 IDebugCheats 的在關掉時清作弊；ESC 選單開著時也先停用）、測試木樁（TrainingDummy）、F12「玩家」頁開關的測試修正（TestModifierData）、狂戰貓的 F8–F10 架式姿勢與 F11 受擊反應測試（BerserkerCatDebugTools，T36、T38） |
| `Assets/Scripts/Editor` | 編輯器工具（音效〔Dec 9：SoundTableEditor：Builder 用的 Ensure／Synth、Tools > Audio > Validate 與打包前檢查；音效 ID 欄位的下拉選單 SoundIdDrawer；Tools > Audio > Sound Table 對照表視窗 SoundTableWindow〕、遊戲文字〔Dec 8：GameTextEditor 讀寫 JSON、Builder 用的 Ensure、Tools > Text > Validate 與打包前檢查；LocText 的 Inspector LocTextDrawer；場景存檔時接固定文字的 SceneTextLinker〕、DebugToolsBuilder〔每個 Boss 戰場景的開發者工具〕、TitleBuilder〔Tools > Title > Build Title：標題畫面〕、BerserkerCatArenaBuilder〔Tools > Berserker Cat > Build Arena：狂戰貓的場景與 Boss 定義，T35〕、BerserkerCatBuilder〔Tools > Berserker Cat > Build Boss：狂戰貓（模型的部件與蒙皮在 partial BerserkerCatModelBuilder）、BattleManager、戰鬥 UI 與開發者工具，T36；T39 起建持刀招式、T40 起建跳斬、擲刃、取刀技與場上的刀、T41 起建空手招〕、BerserkerCatAudioBuilder〔狂戰貓招式的佔位合成音，T39；T40 加鈴鐺；T41 加空手招；T42 加怒吼；T43 加接刀、狂嵐旋斬、刀身裂紋；T44 加岩板破土、升月、心跳、哚、墜月、碎石；T45 加低沉呼嚕、打哈欠；Dec 3 加熔岩山頂的遠雷與雨聲〕、BerserkerCatSceneryBuilder〔Tools > Berserker Cat > Build Scenery：熔岩山頂的佈景、天色、雷雨與掉進虛空，Build Arena 最後會跑，Dec 3〕、BerserkerCatIntroBuilder〔BerserkerCatBuilder 的 partial：登場演出、字卡、鏡頭重點，T45〕、BerserkerCatMoveSetBuilder〔BerserkerCatBuilder 的 partial：Dec 25 的六個新招與架式表候選〕、BerserkerCatFinisherBuilder〔BerserkerCatBuilder 的 partial：墜月的資料、刀月、岩板、貓眼、BerserkerCatFinisher 與場景的 BerserkerCatFinisherStage，T44〕、GuardianChallengeBuilder〔Tools > Prologue > Wire Guardian Challenge：序章裡大樹守衛重複挑戰的出生點、登場跳過與提示，T34〕、ThrowableBuilder〔Tools > Progression > Build Throwables：投擲物的欄位、資料、效果、裝備、飛行物件與獎勵／技能樹改版，Build Game Database 結尾也會跑，Dec 4〕、ThrowableHudBuilder〔Tools > UI > Build Throwable HUD；PlayerSpawnerBuilder.Wire 在沒有時自動建〕、PhotoModeBuilder〔Tools > Hub > Build Photo Mode：營火的拍照模式，Build Hub 也會跑，Dec 4〕、ChiefBuilder〔Tools > Hub > Build Chief：村長的模型、骨架、提燈與接線，Build Hub 也會跑，Dec 23〕、SkinnedMeshCopy〔把 FBX 網格複製成蒙皮網格，大樹守衛與村長共用〕、HubGuideBuilder〔Tools > Hub > Build Guide：功能引導，Build Hub 也會跑，Dec 11〕、SaveFileBuildCheck〔打包前擋 Assets 裡的 save*.json〕、ArenaBuilder、DaoDunDogBuilder、CameraRigBuilder、TrainingDummyBuilder、BossBuilder（模型在 partial OiiaCatModelBuilder、連招與新招在 partial OiiaCatMoveSetBuilder）、HazardBuilder、IntroCutsceneBuilder、TransitionCutsceneBuilder、BattleUIBuilder、PlaceholderAudioBuilder、BalancePanelBuilder、CombatFeedbackBuilder、PauseMenuBuilder、SceneFlowBuilder、HubBuilder、HubUIBuilder、PlayerSpawnerBuilder、ProgressionBuilder、GameDatabaseValidator；美術管線：ArtImportPostprocessor〔Assets/Art 的匯入設定、材質依名稱對應〕、ArtLibrary〔模型 id → FBX，Builder 用 `ArtLibrary.Spawn` 放模型或退回佔位幾何〕、ArtTools〔Tools > Art；基礎後處理 VP_LowPolyBase〕、序章佈景 PrologueSceneryBuilder〔Tools > Prologue > Build Scenery：地面、森林、草叢、道具、遠山〕、OIIA 貓大迴旋的舞台 GrandSpinStageBuilder〔Tools > Boss > Build Grand Spin Stage；Build Boss、Build Intro 也會跑，Dec 26〕、競技場暗林 ArenaSceneryBuilder〔Tools > Arena > Build Scenery：地面、撞牆圈、入口、地板小件、樹林、草叢、道具〕、休息區佈景 HubSceneryBuilder〔Tools > Hub > Build Scenery：地面、樹、站點模型、小道具、草叢；Tools > Hub > Apply Atmosphere：漸層天空與基礎後處理〕），不會進 build |
| `Assets/ScriptableObjects` | 數值資產（`.asset`），依系統分子資料夾：`Arena/`（ArenaData、Atmosphere 天色）、`Boss/`（BossStats）、`Boss/Phases/`、`Boss/Moves/Phase1/`（第一階段 5 招）、`Boss/Moves/Phase2/`（第二階段 4 個強化招，和第一階段同一招共用類別；新招龍捲風、幻影分身與終極技大迴旋）、`Cutscene/`（IntroCutsceneSettings）、`Battle/`（BattleSettings）、`UI/`（BattleUIData：血條刻度、動畫時間、顏色、文字；PauseMenuData：ESC 選單的文字、顏色、改鍵清單；InputNameData：按鍵顯示名稱；TitleUIData：標題畫面的文字與版面）、`Title/`（TitleLayout：標題畫面的鏡頭構圖）、`Options/`（GameOptionsData：玩家設定的預設值；Difficulty：各難度的修正值）、`Feedback/`（CombatFeedback：打擊回饋的音效、音量、鏡頭震動）、`Debug/`（測試木樁、T19 的測試修正 TestModifiers）、`Progression/`（SceneFlowData、GameDatabase、CharacterRoster；`Characters/` 是各角色的 CharacterDefinition 與基礎數值，刀盾狗的是 `DaoDunDog.asset`、`DaoDunDogStats.asset`（T18 以前的 `Player/PlayerStats.asset`，GUID 不變），測試狗（T21）是 `TestDog.asset`、`TestDogStats.asset`；`Equipment/`（T22）是欄位種類 `Slot_Collar`／`Slot_Amulet`、厚皮項圈 `ThickCollar`、反擊護符 `CounterAmulet` 與它的效果 `ParryHeal`；`SkillTrees/`（T23）是刀盾狗 `DaoDunDogTree`、測試狗 `TestDogTree`；`Bosses/`（T24）是 OIIA 貓 `OiiaCat`（T35 起另有狂戰貓 `BerserkerCat`）；`Quests/`（T24）是測試任務 `SpinTheCat`；`Throwables/`（Dec 4）是被捕捉的 OIIA 的數值 `CapturedOiia`，裝備在 `Equipment/CapturedOiia`、效果 `Equipment/CapturedOiiaThrow`、欄位 `Equipment/Slot_Throwable`）、`Hub/`（T20 起：HubLayout 版面、HubAtmosphere 休息區天色、HubUIData 介面文字與顏色；T24 的 HubStory 村長名稱、開場與閒聊對白；Dec 4 的 PhotoMode 拍照模式的鏡頭速度、範圍與預設角度 2；Dec 11 的 HubGuide 功能引導的觸發任務、「!」的對象與光點路徑）；序章：`Tutorial/`（Tutorial、`Steps/` 七步、對白鏡頭 TutorialStaging）、`Prologue/`（DaisyMentor、TrainingSapling、呼喚孩子的 AngrySapling）、`Boss/Guardian/`（守衛的 Stats、Arena、Phases、Moves）；狂戰貓（T36）：`Boss/BerserkerCat/`（Stats、Phases、BerserkerCat 尺寸與構圖、Arena；T37 的架式表 `Stances` 與假招式 `Moves/Phase1/`；T43 的第二階段新招 `Moves/Phase2/`；T44 的墜月 `Moves/Finisher/`：歸位 `Return`、墜月 `Moonfall`；Dec 3 的熔岩山頂：佈景與天色 `Scenery`、雷雨 `Weather`、掉進虛空 `VoidFall`）、`Battle/BerserkerCatBattle`、`UI/BerserkerCatBattleUI`、`Battle/GuardianBattle`、`Cutscene/PrologueCutscene`（與 `Cutscene/Prologue/` 後處理）、`Cutscene/BerserkerCatIntroSettings`（狂戰貓登場的字卡與長按秒數，T45）、`Cutscene/BerserkerCatCamera`（狂戰貓的鏡頭重點，T45）、`Progression/PrologueLayout`、`Feedback/TelegraphPalette` |
| `Assets/Timelines` | Timeline 資產：`Intro.playable`（開場 14.5 秒）、`Transition.playable`（轉階段 5.0 秒）；鏡頭與各效果的時間點都在這裡調；`Timelines/BerserkerCat/Transition.playable`：狂戰貓轉階段（5.1 秒，T43、Dec 24 加長，BerserkerCatBuilder 只在不存在時建立）、`Timelines/BerserkerCat/Intro.playable`：狂戰貓登場（10.5 秒，T45，同上）；`Timelines/Prologue/`：序章開場 `PrologueOpening`（3.5 秒）、`GuardianEntrance`、`GuardianTransition`、`Knockdown`、`GuardianVictory`、休息區醒來 `HubWake`（PrologueCutsceneBuilder 只在不存在時建立） |
| `Assets/Prefabs` | 玩家角色（`Prefabs/Characters/DaoDunDog.prefab` 與測試狗的 prefab variant `DaoDunDog_Test.prefab`，DaoDunDogBuilder 產生）、Boss（`OiiaCat`、幻影 `OiiaCatPhantom`，BossBuilder 產生；狂戰貓 `BerserkerCat`，BerserkerCatBuilder 產生，T36）、UI 的 prefab、投擲物的飛行物件（`Prefabs/Throwables/CapturedOiia.prefab`，ThrowableBuilder 每次重建）；`Prefabs/Hazards` 是地面提示、Hazard 與特效，由 HazardBuilder 產生，重建會覆寫 |
| `Assets/Shaders` | 自製 shader（都是手寫 JSON 的 URP Decal Shader Graph，Custom Function 用 UV 畫圖）：`TelegraphDecal.shadergraph`（地面範圍提示：圓、環、長方形、扇形、十字、全場挖最多 3 個安全圈，可裁切到場地內；序章修正 C1 擴充；圓／環可切成等角度的小段，參數借用 Size.zw 與 Field.w）、`MagicCircleDecal.shadergraph`（魔法陣：雙環、符文帶、倒五芒星，由中心描繪、外圈分段點亮；`_Holes` 加上 Size.y、Params.w 是大迴旋安全區的熄滅區） |
| `Assets/Scenes` | `Title.unity`（標題畫面，TitleBuilder 產生；背景是休息區佈景的複本）、`Hub.unity`（休息區，HubBuilder 產生）、`BossArena.unity`（`SampleScene` 是範本殘留，不在 Build Settings）、`Prologue.unity`（序章，PrologueBuilder）、`BerserkerCatArena.unity`（狂戰貓，BerserkerCatArenaBuilder 從序章複製，再由 BerserkerCatSceneryBuilder 換成熔岩山頂）；T33 刪掉了開機分流的 `Boot.unity` |
| `Assets/Audio` | 音效對照表 `Resources/SoundTable.asset` 與音檔（Dec 9 起依音效 ID 放：`Sfx/<系統>/`、`Music/<系統>/`、`Ambient/<系統>/`、`Ui/<系統>/`，檔名是 ID 的最後一段，變化版加 `_1.._n`）；佔位音由各 AudioBuilder 合成，對照表的「佔位」勾著的才會被重建覆寫；OIIA 戰鬥音樂（`music.oiia_cat.battle`）與狂戰貓戰鬥音樂（`music.berserker_cat.battle`）還沒有檔案，放進 `Music/` 後在對照表那一列指定（重跑 IntroCutsceneBuilder 也會把路徑含 oiia_bgm 的音檔填進空的那一列）；規則見下方「音效」 |
| `Assets/Models` | 模型、網格、材質；`Models/Arena`、`Models/DaoDunDog`、`Models/TrainingDummy`、`Models/OiiaCat`、`Models/Hazards`、`Models/Cutscene`、`Models/Hub` 由 Builder 自動產生，重建會覆寫網格；`Models/UI` 是 BattleUIBuilder 產生的 UI 圖（處決標記的圓環），`Models/UI/Equipment` 是 ProgressionBuilder 產生的裝備佔位圖示（T22），都只在不存在時產生；`Models/Prologue/Scenery/Ground.asset` 是序章的地面網格，PrologueSceneryBuilder 每次覆寫；`Models/BerserkerCatArena` 是狂戰貓熔岩山頂的網格（BerserkerCatSceneryBuilder 每次覆寫）、材質、天空與後處理 `StormVolume`（Dec 3） |
| `Assets/Settings` | URP 與 Volume 設定（範本自帶）；`PC_Renderer` 加了 Decal Renderer Feature（T4，地面範圍提示用） |
| `docs/` | 企劃書（狂戰貓是 `boss-berserker-cat.md`）；`docs/Art/` 是美術改造計畫與角色接口規格 |
| `Art/` | 放在 Assets 外的美術原始檔：`Art/草圖/<角色>/` 角色草稿；`Art/參考圖/` 風格參考圖（.gitignore 排除，不 commit、不 push）；`Art/Blender/` 是建模腳本（`lib/lowpoly_kit.py`、`palette/`、`assets/`、合成圖 `preview/`、`.blend`），怎麼跑見 `Art/Blender/README.md`；`Art/Audio/` 是正式音效的產生腳本 |
| `Assets/Art` | 正式模型：`Models/<類別>/*.fbx`（只有 Blender 的匯出腳本寫入，Builder 永不寫入）、色票 `Textures/T_Palette*.png`、`Materials/M_Palette*.mat`（`M_Palette_Foliage` 是雙面的，給草與葉片）；漸層天空 `Shaders/SkyGradient.shader` 與 `Materials/Sky_*.mat`；三個場景共用的基礎後處理 `Settings/VP_LowPolyBase.asset`；清單在 `ScriptableObjects/Art/ArtLibrary.asset` |
| `Assets/Text` | 遊戲文字（Dec 8）：`<語言>/*.json`（目前只有 `zh_tw`，一個檔一類文字，平的 `{ "key": "文字" }`），`Resources/GameTextManifest.asset` 是語言與檔案清單（Assets/Text 有變動時自動重建）；規則見下方「遊戲文字」 |

ScriptableObject 的「類別」寫在 `Scripts/` 對應的系統資料夾，「資產」放在 `ScriptableObjects/`。

## 程式規範

### 數值一律放 ScriptableObject，不寫死

- 所有玩法數值（HP、傷害、速度、距離、時間、冷卻、耐力、失衡值、機率權重…）都定義在 ScriptableObject；MonoBehaviour 用 `[SerializeField]` 引用 SO 來讀。
- 程式裡不出現玩法相關的魔術數字。可以直接寫的只有 0、1、數學常數，以及純視覺或編輯器工具的參數（例如 Gizmo 顏色）。
- 調平衡只改 `.asset`，不改程式。
- 執行期不要寫入 SO 的欄位：SO 是共用資產，Play 模式中改了會留在檔案裡。需要可變的狀態（目前 HP、剩餘冷卻）就放在元件自己的欄位。
- 競技場半徑、牆高、出生點在 `ScriptableObjects/Arena/ArenaData.asset`；Boss 衝撞、安全區、衝擊波推人等玩法也讀這一份。
- 難度（T15）不改也不複製 SO：`DifficultyData`（`ScriptableObjects/Options/Difficulty.asset`）的修正值由 BattleManager 在 Awake 交給 `PlayerController.SetDifficulty`、`BossController.SetDifficulty`，各元件讀數值時才加上（`Difficulty` 屬性）。新增修正項目時在 `DifficultyModifiers` 加欄位（預設值 = 不修正），在讀那個數值的地方加上去。

### 系統之間用 C# event 溝通

- 發送方宣告 `public event Action<...> OnXxx;`，命名用 `On` + 發生的事：`OnBossHealthChanged`、`OnPhaseChanged`、`OnParry`。
- 訂閱方在 `OnEnable` 訂閱、`OnDisable` 退訂。
- UI 與演出只訂閱事件，不直接讀其他元件的欄位。
- 引用用 `[SerializeField]` 在 Inspector 接好；同一個 GameObject 上的元件可以在 `Awake` 用 `GetComponent` 取。
- **執行期程式禁用** `FindObjectOfType`、`FindAnyObjectByType`、`FindFirstObjectByType`、`FindObjectsByType`、`GameObject.Find`、`FindWithTag`，也不用 static singleton 互相存取。`Scripts/Editor` 底下的編輯器工具不受此限。
- 依賴方向只能往下，不能互相引用（之後接回主遊戲、加 asmdef 才拆得開）：
  Core（最底層）← Hazards ← Player ← Camera ← Boss ← Cutscene ← Progression ← Battle／Hub／Title ← UI／Debug。Boss 不引用 Player、Player 不引用 Camera、Core 不引用任何系統；Battle、Hub、Title 互不引用，都只靠 Progression 的 SceneFlow 換場景。休息區與標題畫面的介面放 `BossFight.UI`，只訂閱 Hub／Title 與 Progression 的事件。
  需要反方向的資訊時，由下層發事件或把結果放進回傳值（例如盾反失衡值走 `DamageOutcome`／`HitReport`）。新增 `using BossFight.*` 前先確認方向。
- 第一個 static 例外是 `Core/BattleSession`（每隻 Boss 第幾次挑戰〔T36 起依 Boss id〕、看過開場沒有〔T45 起依 Boss id〕、看過轉階段沒有〔T43 起依 Boss id〕、ESC 選單的秘技解鎖了沒有、T44 起「重試從第幾個階段開始」與「這次是重試」〔依 Boss id〕）：重新載入場景後元件都是新的，跨場景的資料要放在活得比場景久的地方。它只放這些值、不放元件引用，進 Play 模式時清空；只有 BattleManager 讀寫，其他系統透過 BattleManager 的事件或參數得知（選單呼叫 `BattleManager.UnlockDeveloperOptions`、訂閱 `OnDeveloperOptionsUnlocked`）。唯一的例外是休息區的 HubManager（T20，使用者決定）：秘技解鎖也讀寫（`HubManager.UnlockDeveloperOptions`／`OnDeveloperOptionsUnlocked`），兩個場景共用。T34 起另有傳送門重複挑戰的兩個值，依 Boss id 分開記（第幾次挑戰 `BeginChallengeAttempt`、看過登場 `MarkChallengeEntranceSeen`），只有序章的 PrologueOutcome／PrologueCutsceneFlow 在重複挑戰時讀寫。
- 第二個 static 例外是 `Core/ProfileStore`（存檔）：只放純資料，存的是 id 字串，不放 SO 或元件引用（之後 Progression 用 GameDatabase 把 id 換回資產）。T31 起有四個存檔欄位（`ProfileStore.SlotCount`）：存在 `Application.persistentDataPath/save_slot1..4.json`（JsonUtility；編輯器另用 `save_editor_slot1..4.json`，跟同一台電腦上的發布版分開；下面背景驗收寫的「備份 `save.json`」指的都是這些欄位檔），有變動就存目前欄位、離開遊戲再存一次；讀檔失敗時把壞檔改名成那一格的 `.bak.json`、開新檔並在 Console 警告。目前欄位（`ActiveSlot`）由標題畫面 `SelectSlot`／`StartNewProfile` 決定，記在 PlayerPrefs（`BossFight.Profile.LastSlot`），直接在 Hub、BossArena、Prologue 按 Play 時用上次的欄位；`PeekSlot` 讀某一格的摘要（不切換、不改檔），`DeleteSlot` 刪檔；`ProfileData.lastSaved` 是最後存檔時間（標題畫面顯示）。舊的單一存檔（使用者決定）：編輯器第一次用到欄位時 `save_editor.json` 搬成欄位 1（已經有欄位就改名成 `save_editor.legacy.json` 留著），打包版不遷移舊的 `save.json`、四格一開始都是空的。存檔不在 Assets 裡，本來就不會進 build；`Editor/SaveFileBuildCheck` 打包前再擋一次 Assets 裡的 `save*.json`。第一次讀到時才載入，進 Play 模式時清掉載入狀態（Domain Reload 關閉時也會重新讀檔）。「這次要在哪個出生點出現」（`SetArrival`／`PeekArrival`／`TakeArrival`）只活在這次執行、不寫進檔案：新場景的 PlayerSpawner 先看（決定生成位置），SceneFlow 再取走（決定要不要淡入）。玩家設定照舊存 PlayerPrefs（GameOptions），兩者分開。存檔只加欄位時版本號不用改（舊檔讀到的是空清單，Load 補 null）；T22 加了已解鎖裝備、「新」標記與各角色的穿戴（`CharacterEquipmentSave`：角色 id 加上照 `equipmentSlots` 順序的裝備 id）；T23 加了技能點池 `skillPoints`（全帳號共用）與各角色學過的技能（`CharacterSkillsSave`：角色 id、節點 id、付過的點數 `spent`）；T24 加了看過開場劇情 `storyIntroSeen`、已接任務 `acceptedQuests` 與已完成任務 `completedQuests`（「可回報」不存，由擊敗紀錄算）；T34 加了傳送門播過解鎖演出的 Boss `portalUnlocksSeen`；Dec 11 加了開始過的功能引導 `guidesSeen` 與還沒點過的黃色「!」`guideBadges`。
- 第三個 static 例外是 `Core/GameText`（遊戲文字，Dec 8 使用者決定）：只放從 JSON 讀進來的 key → 文字對照與目前語言，不放元件引用；第一次讀字時用 `Resources.Load` 讀清單 `GameTextManifest` 再讀那個語言的 JSON，進 Play 模式時清空。任何系統都可以讀（`GameText.Get`／`Format`，資料欄位的 `LocText` 自己會查），換語言是 `GameText.SetLanguage`，送 `OnLanguageChanged`。規則見下方「遊戲文字」。
  Debug 另有一個例外：`Debug/BalanceDebugPanel` 用 static 欄位保留 SO 複本與每場紀錄，讓 F12 的調整值在重試後還在；整個檔案包在 Debug 程式的編譯條件裡（見下方「其他」），進 Play 模式時清空、離開時銷毀複本。遊戲程式不能讀它。

### 命名空間

`BossFight.<資料夾>`，但下面三個例外是為了不遮蔽 Unity 的型別（在 `BossFight.*` 底下，`BossFight.Camera` 會讓所有 `Camera.main` 編譯失敗，`Debug`、`Editor` 同理）：

| 資料夾 | 命名空間 |
| --- | --- |
| Battle / Core / Player / Boss / Boss/Moves / Hazards / Cutscene / UI | `BossFight.Battle`、`BossFight.Core`、`BossFight.Player`、`BossFight.Boss`、`BossFight.Boss.Moves`、`BossFight.Hazards`、`BossFight.Cutscene`、`BossFight.UI` |
| Camera | `BossFight.Cameras` |
| Debug | `BossFight.DebugTools` |
| Editor | `BossFight.EditorTools` |

不要宣告名為 `Boss` 的類別（會跟 `BossFight.Boss` 命名空間衝突）。

### 遊戲文字（Dec 8，使用者決定）

- 玩家看得到的文字（介面、對白、名稱、說明、勝敗畫面、Debug 面板與 F 鍵訊息）一律放在 `Assets/Text/<語言>/*.json`，程式與資產裡不寫中文。例外：`[Tooltip]`／`[Header]`、`Debug.Log*`、例外訊息、編輯器工具的對話框與檢查訊息、GameDatabase 的檢查訊息。
- key 是小寫英數與底線、用 `.` 分段，**第一段是檔名**：`ui_hub.blacksmith.title` 寫在 `ui_hub.json`。目前的檔案：`ui_battle`、`ui_hub`、`ui_hud`、`ui_input`、`ui_pause`、`ui_title`、`ui_tutorial`（介面）、`story_hub`、`quest`、`tutorial`、`prologue`、`cutscene`（劇情與演出）、`character`、`equipment`、`skill`、`boss`（名稱與說明）、`debug`（開發者工具）。新增檔案直接加 JSON，清單會自動重建。
- 資產的文字欄位用 `Core/LocText`（只存 key；隱含轉成 string，讀的程式照舊）；清單用 `List<LocText>`／`LocText[]`。Inspector 的 LocText 欄位直接顯示與編輯預設語言（`zh_tw`）的文字，改完按「寫入」或離開欄位就寫回 JSON；「產生 key」照 `<檔名>.<資產>.<欄位>` 建議一個。共用型別（介面資料）在 canonical 資產上的 key 沒有擁有者那一段（`ui_battle.victory_title`），其他資產值不同時才加（`ui_battle.berserker_cat_battle_ui.fallback_boss_name`）；內容型別依 id 或路徑（`quest.spin_the_cat.offer_lines.0`、`boss.berserker_cat.moves.phase1.slash.display_name`）。
- 程式裡的文字用 `GameText.Get("key")`，有變數的用 `GameText.Format("key", args…)`（JSON 裡是 `{0}`、`{1:0.0}`，跟 string.Format 一樣；格式錯誤時會警告並顯示原文）。找不到的 key 顯示成 `[key]` 並警告一次，預設語言以外找不到時退回 `zh_tw`。Debug 程式的 key 是 `debug.<檔案>.<成員>.<n>`；`static readonly` 的名稱陣列改成屬性（`=> new[] { GameText.Get(…) }`），靜態初始化時不能讀 Resources。
- 場景裡固定不變的 uGUI 文字（按鈕、頁面標題）掛 `UI/LocalizedText`：Build Settings 裡的場景存檔時 `Editor/SceneTextLinker` 自動把「內容剛好等於某個 key 的文字、沒有被程式欄位直接引用」的 Text 掛上（Builder 存檔時也會；Tools > Text > Link Scene Labels 手動跑目前場景）。LocalizedText 記下掛上時的字（`authored`），執行時字被介面程式改過就不動，所以清單列、說明這類程式寫的字不會被蓋掉。改了 JSON 不用重跑 Builder。
- Builder 寫文字用 `GameTextEditor.Ensure(key, 文字)`（key 已經有文字就不覆寫，資產調過的字不會被蓋掉；文字是空的回傳空的 LocText）；Boss 招式與階段的名稱用 `GameTextEditor.BossName(資產, 文字)`（key 由資產路徑算），新資產的 init 要包在 `GameTextEditor.CreatingAsset(path, …)` 裡（各 Builder 的 GetOrCreate 已經包好）。
- 檢查：Tools > Text > Validate（JSON 讀不讀得到、key 格式與檔名、重複、資產／場景／prefab 與執行期程式用到的 key 在 `zh_tw` 找不到 = 錯誤；沒用到的 key、其他語言少的 key = 警告；其他語言的 `{n}` 要跟 `zh_tw` 一樣）。打包前也會跑，有錯就停止打包。編輯器工具（`Scripts/Editor`）裡的字串不算「用到」。
- 在地化：加 `Assets/Text/<語言>/` 放同名的 JSON（不必每個 key 都有，少的退回 `zh_tw`），清單自動加上；執行期 `GameText.SetLanguage("<語言>")`。介面字型（LegacyRuntime）還沒換，加語言時要確認字型有那個語言的字。
- JSON 是 UTF-8（沒有 BOM）、中文不跳脫、兩格縮排、新 key 加在最後；手改 JSON 時保持這個格式（`GameTextEditor` 與 Inspector 寫入時也照這個）。

### 音效（Dec 9，使用者決定）

- 所有聲音（音效、音樂、環境音、介面音、演出 Timeline 的音效）都用音效 ID 指定，檔案與聲音設定只在音效對照表 `Assets/Audio/Resources/SoundTable.asset`（`Core/SoundTable`，執行期用 `SoundTable.Load()` 讀；Tools > Audio > Sound Table 打開對照表視窗：分類篩選、搜尋、試聽、用在哪裡、改 ID 前要先沒人用）。程式與資產裡不再直接引用 AudioClip（例外：Builder 合成佔位音、編輯器的試聽）。
- ID 是小寫英數與底線、用 `.` 分段、至少三段，**第一段是分類**：`sfx`（音效）、`music`、`amb`（循環環境音）、`ui`；第二段是系統（`player`、`boss`、`oiia_cat`、`berserker_cat`、`guardian`、`tutorial`、`throwable`、`weather`、`oiia_cutscene`、`prologue_cutscene`、`menu`、`hub`、`prologue`、`lava_summit`…），例如 `sfx.player.parry`、`music.prologue.tutorial`。ID 代表「一個事件」，不是一個檔案：不同事件可以共用同一個檔案、各自有音量（`ui.menu.sfx_preview` 借 `sfx.player.block` 的檔案）。
- 對照表一列：ID、檔案（可以好幾個，播的時候隨機挑一個，變化版）、音量（線性，乘在原本的分類音量上）、音高隨機範圍、3D 距離（只有 `Play3D` 用）、「佔位」、備註。分類由 ID 第一段決定。鏡頭震動不在對照表：`FeedbackCue` 是「音效 ID ＋ 震動」，震動照舊在 CombatFeedbackData。
- 欄位型別用 `Core/SoundId`（只存 ID 字串）；Inspector 是可以搜尋的下拉選單，旁邊有試聽與「在對照表打開」，ID 不在表裡標紅、那一列沒有檔案標橘。播放：`AudioManager.Play(id)`（2D 音效）、`Play3D(id, 位置)`、`PlayUi(id)`（暫停中也響）、`PlayMusic(id)`／`battleMusic`（音樂）；場景裡循環的環境音用 AudioSource 加 `Core/SoundLoop`（AudioSource 的 Play On Awake 關著，SoundLoop 填好檔案再播）；演出 Timeline 用 `Cutscene/SoundCueTrack`（AudioTrack 的子類別，綁 AudioSource、排程與編輯模式預覽照 AudioTrack）上的 `SoundCueClip`（Timeline 的音效片段沒有音高，音高隨機不套用）。
- 檔案位置照 ID：`Assets/Audio/<Sfx|Music|Ambient|Ui>/<系統的 PascalCase>/<最後一段>.wav`（變化版 `_1.._n`）；共用的檔案放在第一個用它的 ID 那裡。搬或改名在 Unity 裡做（GUID 不變，對照表的引用不斷）。
- Builder：`SoundTableEditor.Ensure(id, 檔案, 音量, init)` 登記一列（表裡沒有才新增；有列但沒有檔案只補檔案；已經有檔案就不動，資產調過的不會被蓋掉），`SoundTableEditor.Synth(id, 合成, 取樣率, …)` 寫佔位音（檔案不存在就寫；`overwrite` 時只覆寫「用到它的列全是佔位」的檔案），`SoundTableEditor.SetSound(物件, 欄位, id)` 寫元件或資產上的 SoundId，最後 `SoundTableEditor.Save()`。換成正式音效：在對照表那一列換檔案、取消「佔位」，之後重跑 Builder 不會蓋掉。
- 檢查：Tools > Audio > Validate（ID 格式、重複、資產／場景／prefab／Timeline 與執行期程式用到的 ID 不在表裡 = 錯誤；那一列沒有檔案、檔案清單裡有空格、音高範圍反了、沒被用到的列、`Assets/Audio` 裡不在表上的音檔 = 警告）。打包前也會跑，有錯就停止打包。執行期找不到的 ID 每個只警告一次、不出聲。
- 勾著「佔位」的列是各 AudioBuilder 合成的佔位音。沒有檔案的只有兩首戰鬥音樂（`music.oiia_cat.battle`、`music.berserker_cat.battle`），Validate 會警告、執行時沒有音樂。
- 正式音效（取消「佔位」）目前只有 OIIA 貓大迴旋的 11 個：`sfx.oiia_cat.ult_*` 與 `sfx.oiia_cat.grand_spin_landing`，由 `Art/Audio/oiia_ult.py` 產生（只需要 numpy，可以用 Blender 內附的 Python 跑）。要調就改腳本重跑，檔名與 GUID 不變；不要加回 PlaceholderAudioBuilder。方向是有壓迫感的技能音效（低音轟鳴、重鼓、旋風），**不要唱出 O-I-I-A**（使用者決定）：三拍一拍比一拍重，俯衝前幾乎全靜音，落地最大聲。

### 其他

- 玩家（T18 起）由 `Progression/PlayerSpawner` 生成，場景裡不放玩家物件：
  - 要用玩家的元件實作 `IPlayerBinding`（`BindPlayer(PlayerRig)`），不再用 `[SerializeField]` 接玩家。spawner 是 `[DefaultExecutionOrder(-1000)]`，在 Awake 生成角色後對接收者清單 `BindPlayer`，所以第一次呼叫時接收者的 Awake／OnEnable 都還沒跑：這裡只記引用（要用同物件的元件就自己 `GetComponent`），照原本的規則在 OnEnable 訂閱。
  - `BindPlayer` 要能處理換人（`PlayerSpawner.ReplaceCharacter`，T21 營火用）：用自己的 `subscribed` 旗標（OnEnable 設 true、OnDisable 設 false）判斷，已訂閱就先退訂舊角色、換引用、再訂閱新角色。不要用 `isActiveAndEnabled` 判斷（第一次呼叫時還沒 OnEnable）。
  - 接收者清單、Main Camera、LockOnTarget、ExecutionTarget、AudioManager、BossController 都由 `PlayerSpawnerBuilder.Wire` 自動收集（Tools > Player > Wire Player Spawner；會建立或重建這些物件的 Builder 結束時都會跑）。新增接收者後重跑一次 Wire 即可。
  - 角色身上原本引用場景物件的欄位（PlayerController 的 `cameraTransform`、`lockTargets`、`executionTargets`，FeedbackEmitter 的 `audioManager`）由 spawner 生成後經 `PlayerRig.SetSceneReferences` 填入；Boss 的目標用 `BossController.SetTarget`（Boss 不引用 Player）；鏡頭的 Follow／鎖定群組由 `CameraController.BindPlayer` 換成生成的角色（第一次 Bind 時把自由視角轉到角色背後，換角色時保留視角）。
  - spawner 底下有一隻 EditorOnly 的預覽模型（`PreviewCharacter`，角色 prefab 的實例）：編輯模式下 Timeline 軌道、演出鏡頭的狗臉位置、Cinemachine 的 Follow 都綁它（Builder 用 `PlayerSpawnerBuilder.Preview()` 拿）；進 Play 時 spawner 先把它關掉，`CutsceneDirector.BindPlayer` 把綁定型別是 PlayerController 的軌道（ActorWalk、ActorPush）用 `SetGenericBinding` 改綁生成的角色。正式 build 不會有預覽模型。
  - 出生點：換場景進來時（`ProfileStore.PeekArrival`）依 id 找 spawner 的 `spawnPoints`，否則生成在 spawner 自己的位置與朝向（BossArena 在 PlayerSpawn、休息區在 `Start`）。
- 角色、裝備、技能的數值（T19 起）只能透過 `StatModifier` 改，不在玩家元件裡加特例。數值管線（`Progression/PlayerLoadout`，PlayerSpawner 一份）：
  - 生成時：`CharacterDefinition.baseStats` → `Instantiate` 複本（`HideFlags.DontSave`）→ 所有加值 → 所有倍率（`StatModifierOp.Multiply` 的 value 是增加的比例，0.2 = ×1.2，同一項相加後一次乘）→ 夾回範圍（上限最少 1、格擋減傷 0..1、其他最少 0、骨頭上限四捨五入）→ `PlayerRig.ApplyStats`（換進 PlayerController／Health／Stamina／Attack，送 `OnStatsApplied`）→ 掛效果。舊的複本與效果元件在重新套用時銷毀。
  - 修正依來源登記：`spawner.Loadout.SetSource(key, modifiers, effects)`／`ClearSource(key)`，再 `spawner.ReapplyStats(refill)`（預設補滿血量、耐力與骨頭；F12 調值時不補滿、只夾到上限內）。來源在換角色時保留，由登記的一方自己換。
  - 新增可改的數值：`PlayerStatId` 往後加一項（資產存數字，不要插在中間）、`PlayerLoadout.Modify` 的 switch 加一行。「耐力回復」只對應 `staminaRegen`，舉盾加速回復不受影響。
  - 角色以外要讀玩家數值的元件（CameraController 的視角靈敏度）每次從 `PlayerRig.Stats` 讀，不要自己留引用（重新套用後舊複本會被銷毀）。
  - 技能（T23）：`SkillTreeLoadout.Register` 把目前角色學過的節點（只算目前樹裡還有的節點，前置不再檢查）登記成 `skills` 來源，PlayerSpawner 生成與換角色時跟裝備一起登記；營火學習或重置後 `PlayerSpawner.ReapplySkills`（重新登記 → `ReapplyStats(true)`）。
  - 效果：繼承 `PlayerEffect<TBehaviour>`（SO 只放參數），`TBehaviour : PlayerEffectBehaviour` 掛在角色根物件上、Awake 拿到 `Rig`、OnEnable 訂閱玩家事件；第一個實際效果是 T22 的盾反回血（`ParryHealEffect`）。差異預覽用 `PlayerLoadout.Preview(key, modifiers)`（換掉一個來源後的數值複本，用完要 Destroy）與 `PlayerLoadout.Read`（跟 `Modify` 同一組對應，新增 `PlayerStatId` 時兩個 switch 都要加）。
  - 資產由 ProgressionBuilder（Tools > Progression > Build Game Database）建立；GameDatabase 的 id 檢查在 Tools > Progression > Validate Game Database，打包前也會自動檢查（空 id、同類重複、角色沒接 prefab 或 baseStats 都會停止打包）。新增種類時在 `GameDatabase.Entries` 加。
- 輸入只用新版 Input System，從 `InputSystem.actions` 讀 `Player` map；新動作加進 `InputSystem_Actions.inputactions`。`Player/SkipCutscene`（Space、手把 A）是長按跳過開場與轉階段用的，和 Jump 同鍵；演出期間 PlayerController／CameraController 被 `SetInputLocked` 鎖住，不會跳起來。
- `Player/Interact`（E、手把 Y，T20 拿掉 Hold，按一下就觸發）是休息區站點的互動；手把 Y 跟處決同鍵（休息區沒有處決、Boss 戰沒有互動），所以改鍵清單裡這一列 `checkConflict` 關掉，改鍵時不跟別的動作互換。
- 營火的拍照模式（Dec 4）用自己的 `PhotoMode` map（`.inputactions` 裡），不在改鍵清單裡、也不能改（使用者決定）；按鍵說明是 `HubUIData.photoHints` 的文字，改綁定時兩邊一起改。
- `Player/Pause`（Esc、手把 Start）開關 ESC 選單，不在改鍵清單裡、也不能被綁到別的動作；選單裡的返回另外讀 `UI/Cancel`（Esc、手把 B）。CameraController 不再處理 Esc（以前 Esc 放開游標）。
- 改鍵是 `InputSystem.actions` 的 binding override，由 GameOptions 存成 PlayerPrefs 的 JSON、Awake 時套回去；遊戲程式照常 `FindAction` 就會拿到改過的鍵。鍵鼠頁的「次要」欄是 Keyboard&Mouse 控制組裡的第 2 個綁定，所以只有一個鍵鼠綁定的動作在 `.inputactions` 裡補了空綁定（path 空字串）；改鍵清單（PauseMenuData.bindings）加新動作時也要補。畫面上的按鍵提示用 `BindingText.FirstDisplay` 讀目前的鍵，不要寫死鍵名；控制組用 `BindingText.Group(gamepad)`，gamepad 來自 `InputHintDevice.OnDeviceChanged`（只顯示目前裝置的鍵，不要同時列鍵鼠與手把）。
- 演出（開場、之後的轉階段）由 CutsceneDirector 鎖輸入：`PlayerController.SetInputLocked`（不讀按鍵、不能切換鎖定，只照 `ScriptedMoveTo` 走）、`CameraController.SetInputLocked`（不轉視角），結束前先 `PlayerController.ClearLockTarget` 再用 `CameraController.ResetBehind` 把自由視角擺到玩家背後。場景卸載（返回休息區、重試、離開 Play）時 PlayableDirector 被銷毀也會送 `stopped`，CutsceneDirector 看 `gameObject.scene.isLoaded` 不把它當成演出結束（不收尾、不送 `OnCutsceneFinished`：玩家可能已經先被銷毀，Boss 也不該在卸載中開打）；所以「看過開場／轉階段」由 BattleManager 在開始播時就記，中途離開下次照樣可以跳過。
- 鎖定（中鍵）由 PlayerController 負責：鎖定清單 `lockTargets` 由 PlayerSpawner 生成時交給玩家（PlayerSpawnerBuilder.Wire 收集場景裡所有的 LockOnTarget），結果用 `OnLockTargetChanged` 送出，鏡頭與 Debug 面板訂閱。Dec 4 起（使用者決定）在 `lockOnRange` 內選離鏡頭中心最近的（鏡頭正前方與目標 AimPoint 的夾角最小，原本是離玩家最近的）。
- Timeline 自訂片段要算進度時用片段本身的長度（Track 在 `CreatePlayable` 填進 behaviour 的 `clipDuration`），不要用 `playable.GetDuration()`：片段設成 Hold 延伸時，playable 的長度會包含延伸的部分（約 100 萬秒）。
- Debug 程式整個檔案包在 `#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS`。`BOSSFIGHT_DEV_TOOLS` 是 Player Settings > Standalone 的 Scripting Define Symbols（T15 起加上：alpha 測試版要能用秘技打開開發者模式）；正式版要拿掉 Debug 程式時，從 define 刪掉它即可。Debug 程式裡用到 UnityEditor 的部分另外包 `#if UNITY_EDITOR`（player 編譯沒有 UNITY_EDITOR）。
- Layer：`ArenaWall`（8）用於外牆、入口門與門柱，Boss 撞牆判定用（大樹守衛本體用 Default，不放這層）；`Hurtbox`（9）是受擊範圍的 trigger，Hitbox 只掃這一層。新增 Layer 時記在這裡。
- 傷害一律走 Hitbox → Hurtbox → `IDamageable.TakeDamage`；無敵、格擋、盾反由被打方自己結算，結果（`DamageResult`）用 `Hitbox.OnHit` 回報攻擊方。處決（F）也走這條路，`DamageInfo.isExecution` 為 true（固定傷害，不吃頭暈倍率）。
- 失衡值：玩家攻擊的值放在 `PlayerStats` 的 AttackSpec.imbalance，跟著 `DamageInfo` 送出；盾反的值是 `PlayerStats.parryImbalance`，由 `PlayerHealth.TakeDamage` 放進回傳的 `DamageOutcome.counterImbalance`，經 `HitReport` 回到攻擊方（BossStagger 從 `BossController.OnMoveHit` 拿）。Boss 端的 `BossStagger` 累積，衰減與頭暈倍率在 `BossStats`，上限與頭暈時間在 `BossPhaseData`（T42 起階段可以覆寫衰減速度 `imbalanceDecayRateOverride`，0 = 用 BossStats）。招式要自己加失衡值時用 `BossMove.AddImbalance`。Boss 根物件掛了 `Boss/IBossImbalanceRule`（T42，狂戰貓的 `BerserkerCatImbalanceRule`）時，玩家攻擊與招式命中結果要加多少改問規則，上面那套不用；沒掛的（OIIA 貓、大樹守衛）照舊。玩家攻擊另外帶 `DamageInfo.heavy`（重擊），規則分輕重用。
- 玩家的 CharacterController `minMoveDistance` 要保持 0：站著不動時每幀的重力位移比預設的 0.001 m 還小，`isGrounded` 會一幀有一幀沒有，舉盾、攻擊、跳躍都會失靈。
- 搬移或改名資產要在 Unity 裡做（或用 `AssetDatabase.MoveAsset`），保留 `.meta` 與 GUID，引用才不會斷。
- Builder 每次覆寫程序產生的網格資產時，直接在已存在的 Mesh 上 `Clear()`（有 blend shape 再 `ClearBlendShapes()`）後重填；不要用 `EditorUtility.CopySerialized` 把新 Mesh 複製過去（T36 的蒙皮尾巴這樣做，`AssetDatabase.SaveAssets` 時 Editor 原生當掉）。
- 註解用繁體中文，風格跟現有檔案一致：public 欄位加 `[Tooltip]`，用 `[Header]` 分組，數值欄位加 `[Min]`／`[Range]`。

## 已知技術債

- 刀盾狗 prefab 是用基本形體拼的，沒有骨架，動畫是 DaoDunDogAnimator 的程序化姿勢。
- 第二階段 4 個強化招沿用第一階段的類別（PawSwipeMove、SpinChargeMove、SpinShockwaveMove、ThunderCircleMove），差別全在 `Boss/Moves/Phase2/` 的資料（最後一下強化、連撞次數、圈數、波數）。企劃書沒寫的距離、冷卻、權重先照第一階段同一招；三連拍第 2 → 3 下間隔 0.8 秒、連環衝撞每次撞牆後蓄力 0.6 秒、追蹤落雷第二波在第一波落雷同一刻出現，都是 T7 計畫的預設值，T10 平衡時再看。
- T8 新招都是計畫確認過的預設值，T10 平衡時再看：
  - 龍捲風：不限距離、冷卻 12 秒；判定半徑 1.8 m、高 4 m（跳不過，翻滾可閃）；追蹤時 Boss 穿過玩家；失衡 +40 在硬直開始時加（加滿直接頭暈）。玩家受擊無敵剛好 0.5 秒，所以閃過的那一跳會在下一幀重試（TornadoVortex），站在漩渦裡就是每 0.5 秒 10。
  - 幻影分身：距離 3–6 m、冷卻 5 秒照扭屁股飛撲；召喚 1.0 秒，幻影在本體左右各 3 m；幻影隨機順序先撲、本體最後，每隻伏低 0.6 秒、相隔 0.8 秒；三隻都可擋可盾反，盾反幻影也加 Boss 失衡；幻影被打一下就碎、不扣 Boss 血；飛撲判定用 `Hitbox.Filter` 排除 Boss 本體與幻影。項圈只在這招期間亮。
  - 大迴旋：Dec 26 重做成搶椅子，見「OIIA 貓的大迴旋」一節。觸發方式沒變：狂暴的 `BossPhaseData.entryMove`（BossBuilder 會在空的時候填上），血量首次 ≤ 400 時打斷一切（含頭暈）、清 Hazard，立刻出（MoveChoiceSource.PhaseEntry）；落地頭暈結束（或被處決）才套用狂暴與 1.3 倍音樂。F3 也能單獨出，但不會換階段。
- 大迴旋與幻影分身引用場景的 MagicCircle：BossBuilder 與 IntroCutsceneBuilder 都會用 `BossBuilder.WireMagicCircle` 接上；沒接時只是沒有閃爍與符文熄滅。
- 招式被打斷（Interrupt）時只會收掉「目前這招」放出的 Hazard；已經結束的招放出的衝擊波、落雷會跑完才消失。轉階段（`BeginTransition`）、大迴旋開始、Boss 倒下都會呼叫 `BossController.ClearAllHazards` 收掉所有招式的 Hazard。
- 預兆閃光訂閱 `BossController.OnMoveTelegraph`：進入預兆時依 `BossMoveData.canBlock` 送一次；一招裡某一下要換顏色（例如三連拍第三下紅光）由招式呼叫 `BossMove.Telegraph(canBlock, duration)`，那一下的地面範圍與 `DamageInfo` 由招式自己換（PawSwipeData 的 finisher 欄位）。
- Boss 走位逾時：為了走進某招距離範圍連續走位超過 `BossPhaseData.repositionTimeout`（目前 3 秒）還走不到，開場序列跳過那招、一般選招直接出正在走向的那招（Debug 面板顯示「走位逾時，直接出」）。企劃書沒寫這條，是 Boss 比玩家慢、玩家一直拉開或貼身時不會卡死的保險。
- 地面範圍提示的 Decal angle fade 沒有作用：紅圈碰到外牆時牆腳會染一條（投影深度已降到 0.3 m 減輕）。之後要乾淨的話改用 Rendering Layers 只投在地板上。
- 開場動畫（T6）由 IntroCutsceneBuilder（Tools > Cutscene > Build Intro）產生場景物件並綁定 Timeline（最後也會重建轉階段演出，因為它引用重建後的 MagicCircle、AudioManager、BattleManager；重建 Boss 之後要再跑一次 Build Intro）：軌道依類型綁定，同類型的 CurveTrack／AudioTrack／CameraMoveTrack 依**軌道名稱**、鏡頭片段依**片段名稱**對應同名的鏡頭，改名後重建就要手動綁。Timeline 資產只在不存在時建立（Tools > Cutscene > Reset Intro Timeline 會重排），場景物件每次重建。
- Timeline 視窗在編輯模式預覽時，只看得到鏡頭（Cinemachine、CameraMove）、Activation 與聲音；天色、法陣、閃電、白屏、走位、旋轉這些自訂軌道只在 Play 模式套用（避免預覽改到場景存檔）。
- 開場的暴風雨天色會一直維持到戰鬥結束；太暗就調 `ScriptableObjects/Arena/Atmosphere.asset` 的 storm 與空地月光 `poolIntensity`，再跑 Tools > Arena > Build Weather。
- OIIA 音樂的 BPM 還不知道：魔法陣脈動先用每秒 2 下（`MagicCircle.pulseRate`）。音樂變速（T7 的 1.2、1.3 倍）是 `AudioManager.SetMusicSpeed` 改 pitch，音高會跟著變。
- 開場結束時貓的轉速（720 度/秒）留在 OiiaCatPoser 上，迴旋衝撞的預兆從這個轉速接著加速；第一招不是旋轉的招時（例如用 F3 指定），舉爪或伏低會先讓它停下。
- T0 的比例參考膠囊 `ScaleRef_2m`（EditorOnly，紅色，在 `Spawns` 底下）預設關閉，要對照尺寸時在 Hierarchy 打開（打開時編輯器 Play 會出現在開場的狗身邊）；左上、右上的 Debug 面板（IMGUI）會蓋在開場與字卡上面。正式 build 都不會有。
- 轉階段（T7）：Boss 血量過門檻時自己進入 Transition（無敵、打斷招式、清 Hazard）；BattleManager 播 TransitionCutscene，演出結束時呼叫 `BossController.CompleteTransition` 套用下一階段。有接演出時 BattleManager 會關掉 `BossController.AutoCompleteTransition`；沒接演出時才照 `BossPhaseData.transitionTime` 計時自動結束。演出由 TransitionCutsceneBuilder（Tools > Cutscene > Build Transition／Reset Transition Timeline）建立，鏡頭在執行時由 CutsceneStage 依玩家位置整組轉向；狗離貓不到 6 m 時第 1 步先退到 6 m（特寫才不會穿模），第 5 步推到 `ArenaData.transitionPushRadius`（10 m）。期間不另外設玩家無敵。T14 起轉階段也能跳過：同一次執行看過一次（`BattleSession.TransitionSeen`，BattleManager 在演出開始播時記，跟開場一樣）之後，`CutsceneDirector.Play(true)`；transition 也接 IntroCutsceneSettings（只用 skipHoldTime）。轉階段 Timeline 沒有 SkipTarget 標記，跳過時 CutsceneDirector 在結尾前 0.001 秒 Evaluate 一次再 Pause，下一幀的 LateUpdate 才 Stop（玩家要在輸入還鎖著時照 ScriptedMoveTo 走到被推開的位置）；所以音樂「Restart」與狗的「Pushed Out」兩個片段設成 Hold（TransitionCutsceneBuilder 對已存在的 Timeline 也會補設），其他效果本來就是 Hold 或在結尾歸零。跳過會一幀推開 2 m 以上，所以 `PlayerController.SetInputLocked(false)` 在照腳本走過時會清掉移動速度（不然解除後會滑到牆邊）。
- 第二階段的魔法陣是紅色、鋪滿整個場地（Hold 在轉階段最後的值），地面的紅圈、衝刺路徑疊在上面；看不清楚的話 T10 調 `MagicCircle` 的亮度或 phase2Color。第二階段外觀（電光、殘影）讀 `BossPhaseData.electrified`。
- 失衡值在招式之間也會衰減：只靠盾反時，兩次貓掌連拍之間是 破綻 1.2 + 出招間隔 0.8–1.5 + 預兆 0.5 = 2.5–3.2 秒，間隔抽到超過約 1.3 秒，第 4 次盾反會停在 99（中間砍一刀 +3 就補回）。T10 平衡時再看要不要調整衰減延遲。
- `BossPhaseData.contactDamage`（接觸傷害）只有數值，規則（可否格擋、判定間隔、哪些狀態有效）待企劃書確定後再實作。
- 戰鬥 UI（T9）由 BattleUIBuilder（Tools > UI > Build Battle UI）建立 BattleUI Canvas 與 EventSystem（InputSystemUIInputModule 用內建的 DefaultInputActions，不動 Player map），並接好 BattleManager 的 T9 欄位；Build Intro 會重建 BattleManager，最後也會呼叫它。版面避開左上、右上的 Debug 面板；字型是內建 LegacyRuntime（uGUI Text），之後換 TextMeshPro 時一起換。勝敗畫面出現時 BattleManager 鎖住玩家與鏡頭輸入、`CameraController.SetCursorReleased(true)` 放開游標。Boss 倒地是 OiiaCatPoser.Fall 的佔位動作（往遠離最後一擊的方向倒 80°）。玩家倒下後 Boss 不停手、音樂照播，當作嘲諷（使用者決定；打到倒下的玩家是 Ignored，Hazard 照常放）。轉階段演出期間按 F7 讓玩家倒下的話，演出結束時會解除輸入鎖定（只有 Debug 會發生）。
- 平衡面板（T10）：`DebugTools` 物件上的 BalanceDebugPanel（BalancePanelBuilder 接線；BattleUIBuilder、BossBuilder 結束時也會重接，選單 Tools > Debug > Wire Balance Panel）。它是 `[DefaultExecutionOrder(-999)]`：PlayerSpawner（-1000）生成玩家之後、其他元件之前，Awake 時把 Boss、鏡頭底下元件引用的 BossStats／BossPhaseData／BossMoveData 換成 `Instantiate` 的複本（含階段、開場序列、進場招式的引用），面板只改複本，所以不違反「執行期不寫 SO」；「存回 .asset」只在 Editor、按兩次才用 SerializedObject 寫回面板上那幾個欄位。玩家（T19 起，使用者決定的做法）：面板不換角色身上的 PlayerStats（那是數值管線每次重建的複本），而是把 `PlayerLoadout.BaseStatsSource` 設成自己的基礎值複本再 `ReapplyStats`：面板調的是基礎值（跟難度一樣，修正疊在上面），改了就 `ReapplyStats(false)`（不補滿血量）；有修正時「玩家」頁上方標示提醒，欄位旁顯示「實際」值；存回 .asset 只寫基礎值，所以有裝備時也能用。「玩家」頁最上面是 T19 的測試修正開關（`TestModifiers.asset`：血量 +20、跑速 ×1.2，開關會補滿血量與耐力；跟調整值一樣重試後保留）。開著時預設暫停（timeScale 0，LateUpdate 壓住 HitStop 的還原）、鎖玩家與鏡頭輸入、放開游標。改 Boss 血量上限時門檻照資產比例縮放、目前血量維持比例。新增可調欄位：在 `BuildKnobs` 加一行 `AddKnob`（只支援 float）。試玩流程與回報格式在 `docs/playtest-checklist.md`。
- 打擊回饋（T11）：玩家的 PlayerFeedback、Boss 的 BossImpactFeedback 只訂閱同物件的事件，經同物件的 FeedbackEmitter 播 `CombatFeedbackData` 的 cue（音效經 AudioManager、震動用 CinemachineImpulseSource；自由視角與鎖定兩台鏡頭有 ImpulseListener，演出鏡頭沒有）。招式的衝擊時刻由招式呼叫 `BossMove.Impact(kind, position)`（PounceRunner 直接 `NotifyImpact`），新招要有聲音與震動時記得加。使用者決定不加新的畫面停頓（只有盾反 0.1 秒）；同一幀同一組 cue 只播一次（一波落雷同時劈下不疊加）；翻滾閃過的音效一次翻滾只響一次。CombatFeedbackBuilder（Tools > Feedback > Build Combat Feedback）合成音效、建資產並接線；CameraRigBuilder、BossBuilder、IntroCutsceneBuilder 結尾會重接。資產已存在時數值不動，音效 ID 只填空的欄位（Dec 9 起；對照表已經有的列也不動）。震動量測（相機離玩家約 4.6 m）：被打中約 0.15 m、處決約 0.18 m、大迴旋落地（9 m 外）約 0.5 m；太晃就調 `shakeScale`（0 = 關）。所有音效都是 2D、程序合成的佔位（Dec 9 起每個 cue 存的是音效 ID，檔案與音量在音效對照表，鏡頭震動照舊在 CombatFeedbackData）。
- 刀盾狗耐力與骨頭（T12，使用者指定）：翻滾要有一次的消耗量（25）才能滾（原本「耐力 > 0 就能滾」加上翻滾中回耐力，可以無限連滾）；重擊仍是「> 0 就能劈」。骨頭由 PlayerHealth 累積（訂閱同物件 PlayerAttack.OnAttackHit，結果是 Hit 才算，打碎幻影也算），進度用 `OnBoneProgressChanged` 送給 HUD。總回血量比原本每場 3 根多很多，T10 平衡時留意。
- ESC 選單（T13，使用者指定的項目：設定〔按鍵設定（鍵鼠、控制器）、音量設定、開發者模式〕、重新挑戰、退出遊戲；「繼續」與確認框是計畫的預設）：
  - PauseMenuBuilder（Tools > UI > Build Pause Menu）建 PauseMenu Canvas（sortingOrder 200）、GameOptions 物件（GameOptions＋GamePause）與資產，並接線（Wire：AudioManager、BattleManager、DeveloperMode、Boss 血條與跳過提示的按鍵名稱；Tools > UI > Wire Pause Menu 可單獨跑）。BattleUIBuilder 結束時會呼叫 Build，TransitionCutsceneBuilder、BossBuilder 結束時呼叫 Wire。頁面上的固定文字、按鈕顏色、改鍵頁大小是建立時寫進場景的，改 PauseMenuData 後要重跑；執行時的文字（開發者模式開關、改鍵提示、確認訊息、百分比）直接讀資產。
  - 暫停：GamePause 把 timeScale 設 0（LateUpdate 壓住）、`AudioListener.pause`；音樂與選單試聽的 AudioSource 設成 ignoreListenerPause，調音量時聽得到。BattleManager 在 LateUpdate 看 `GamePause.IsPaused` 鎖／解鎖玩家與鏡頭（解除那一幀玩家的 Update 已經跑完，手把 B／A 關選單不會翻滾或跳起來）；演出中交給演出解鎖，勝敗畫面已出現就維持鎖定。開場、轉階段 Timeline 用遊戲時間，暫停時停住，長按跳過也不累積。
  - 音量沒用 AudioMixer：主音量是 `AudioListener.volume`，音樂乘在 AudioManager.musicVolume 上，音效乘在 Sfx／Ui 與演出 Timeline 音軌的 AudioSource 原本的音量上（線性，不是 dB）。之後要分更多類或加效果再換 AudioMixer。
  - 改鍵：點一格後等按鍵放開才開始聽（點擊用的滑鼠左鍵、Enter、手把 A 不會被當成新鍵）；Esc／Start 取消、鍵鼠次要欄 Delete 清空。同一頁同鍵時互換；次要欄原本空著時，對方是次要鍵就移過來、是主要鍵就不換（主要欄不能空）；長按跳過開場不檢查。手把按鍵名稱用 Xbox 的（InputNameData）。
  - 開發者模式：DeveloperMode 依 GameOptions 開關這個場景的 Debug 工具（BossDebugTools、BalanceDebugPanel、PlayerDebugOverlay，序章再加 PrologueDebugTools；關掉時清掉 F2 無敵、F3 指定招、F11 小樹精無敵；F12 已改的數值留著）；選單開著時也先停用（IMGUI 面板會蓋在選單上，開著的 F12 面板會被關掉）。沒有 Debug 程式的 build（沒有 `BOSSFIGHT_DEV_TOOLS` 的正式 build）選單不顯示這一項。T15 起預設是關，而且開關本身也藏起來（見下方 T15）。
  - 在背景驗收時：Unity 視窗不在前景，Play 模式不跑幀（`Application.runInBackground` 設 true 才會跑），而且 MCP 的模擬按鍵送不進 Input Action；T13 是用反射呼叫選單方法與按鈕驗收的，實際按鍵（Esc 開關、手把 B 返回、改鍵等待按鍵）要在前景手動試。
- 戰鬥提示（T14，alpha 1.0.0 測試回饋）：
  - 頭暈倒數：BossHudUI 收到 `OnStunned(duration)` 後把失衡條切成 ResourceBar 的置中模式，用遊戲時間從 1 收到 0（跟 Boss 的頭暈計時一樣被暫停、畫面停頓停住；處決延長的部分停在 0），顏色固定 stunnedColor，不再閃爍。
  - 處決標記：ExecutionMarkerUI 訂閱 Boss 的 `ExecutionTarget.OnExecutableChanged`，頭暈期間（不看距離）在 Boss 的 LockOnTarget.AimPoint 顯示紅色圓環加中心點；送 `OnShownChanged` 讓 LockOnMarkerUI 先藏起鎖定菱形。
  - 按鍵提示：InputHintDevice 用 `InputSystem.onAnyButtonPress`（鍵盤、滑鼠、手把按鍵）加上每幀看滑鼠移動、搖桿推動判斷裝置，啟動時是鍵鼠；改鍵（`InputSystem.onActionChange` 的 BoundControlsChanged）後也會再送一次，讓提示重讀按鍵。改成依裝置顯示的：處決（BossHudUI）、啃骨頭（PlayerHudUI 的 healKeyText，原本寫死「R」）、跳過（SkipPromptUI）、選單每一頁下方的返回提示（PauseMenuData.navigationHintKeyboard／Gamepad）。勝敗畫面按鈕下的「Enter 確認」提示 T16 已經刪掉（勝敗共用一個元件，兩邊都不顯示），BattleResultUI 不再接 InputHintDevice。返回與確認讀的是 UI map（`*/{Cancel}` 這種 usage 綁定，顯示不出鍵名，也不能改鍵），所以這兩個寫成資產裡的文字。接線在 PauseMenuBuilder.Wire（GameOptions 物件上沒有 InputHintDevice 時會補上）。
  - 大迴旋安全區的漂浮盾牌：HazardBuilder 用圓柱、方塊、球拼的圓盾（正反兩面都有十字紋，材質 `Models/Hazards/Materials/Fx_Shield*`，只在不存在時建立），SafeZone 在圈中央上下浮動、自轉，圈碎掉時碎成一地、掃完衝擊波後收起來。
- 難度與選單秘技（T15，alpha 1.0.0 測試回饋；選項是計畫確認過的預設）：
  - 困難 = 企劃書原本的數值，Difficulty.asset 的 hard 全部不修正；簡單照企劃書「難度」一節。出招預兆 +0.15 加在 `BossMove.TelegraphTime`（每招開頭的預兆，預兆閃光、地面提示、法陣閃爍都跟著變長）；PawSwipeMove 覆寫成 + `pawSwipeFirstStrikeBonus`（取代，不疊加）。招式中段的預兆（幻影伏低、三連拍第三下、連環衝撞撞牆後蓄力、追蹤落雷第二波）不加。失衡值累積的倍率乘在 `BossStagger.AddImbalance`，所有來源都吃到。
  - GameOptions 存難度（PlayerPrefs `BossFight.Options.Difficulty`），預設 `GameOptionsData.defaultDifficulty`（困難）。ESC 主選單「難度」頁：選另一個先確認，確定後 `SetDifficulty` 再 `BattleManager.Retry`；這一場的難度是 BattleManager Awake 時讀到的（`BattleManager.Difficulty`、`BattleResult.difficulty`），F12 的每場紀錄也記難度。F12 調的是基礎值，簡單模式的修正疊在上面。
  - 秘技（`PauseMenuData.developerUnlockCode`）：選單開著、不在等改鍵時，鍵盤方向鍵與 A、B 字母鍵，或手把十字鍵與 A（South）、B（East）。結尾能對上秘技開頭幾個就算幾個（↑↑↑ 還是對到 2）；其他按鍵歸零、換頁或關選單也歸零。8 個方向輸完後先取消選取（手把 A 不會按下按鈕），這時按的 A、B 都算秘技、不當成返回；輸完或輸錯就還原選取。解鎖時選單下方顯示提示、播 `developerUnlockSfx`（佔位用 Sfx_Combat_BoneEarned），記在 BattleSession（重試後還顯示，重開遊戲要重輸）。開發者模式開著（例如存檔是開）時開關一直顯示；開關出現後這個場景不再藏起來。沒顯示時設定頁的「返回」補到它的位置。
  - 背景驗收：秘技是用 `InputSystem.QueueStateEvent` 加 `InputSystem.Update()` 模擬鍵盤與虛擬手把（`InputSystem.AddDevice<Gamepad>`）後反射呼叫 PauseMenuUI 驗的；實體鍵盤、手把要在前景手動試。
- 戰敗畫面（T16，alpha 1.0.0 測試回饋）：BattleUIBuilder 在 Result 底下建 `Victory`、`Defeat` 兩組文字，BattleResultUI 依勝敗只開一組，重試按鈕共用；按鈕下面沒有「Enter 確認」按鍵提示（勝敗都沒有）。戰敗：大字「菜」defeatColorDelay 秒後花 defeatColorTime 秒從 defeatTitleStartColor 轉成 defeatColor（真實時間，SmoothStep）、中字「就多練」，重試按鈕下面是剩餘血量／戰鬥時間／挑戰次數排成的一行小字（defeatStatsSeparator 隔開），再下面是灰色小字 defeatHint（`BattleResult.difficulty` 是簡單時隱藏）。「菜」與「就多練」的高度照字形實際範圍（TextGenerator 的 verts）算成：「菜」下緣到「就多練」上緣 = 「就多練」下緣到重試按鈕上緣 = 51（目前 defeatTitleY 176、defeatSubtitleY -44；改字級或字型時要重算）。戰敗的文字、顏色、字級與各行高度（defeatTitleY／SubtitleY／StatsY／HintY，畫面中心 = 0）都在 BattleUIData，Builder 建立時用、BattleResultUI 在 Awake 再套用一次（改資產不用重建）；重試按鈕的位置（-170、高 84）仍是 Builder 寫死、勝敗共用。勝利畫面版面沒變。背景驗收時 MCP 指令往返要好幾秒，「菜」剛出現的白色是用反射設定 shownAt 再呼叫 Update 檢查顏色曲線（0–0.6 秒白、約 2.6 秒全紅），沒有截到白色的畫面。
- 存檔與場景流程（T17，`docs/hub-progression.md`；選項是計畫確認過的預設）：
  - 休息區 `Hub.unity` 由 HubBuilder（Tools > Hub > Build Hub）整個重建（T20 起的內容見下方「休息區場景」），也把 Build Settings 設成 Title 0、Hub 1、BossArena 2、Prologue 3（`HubBuilder.SetBuildScenes`，T33 起；標題畫面是 Tools > Title > Build Title）。
  - SceneFlow（SceneFlowBuilder，Tools > Progression > Build Scene Flow；PauseMenuBuilder.Wire 最後也會跑）：黑幕淡出 0.2 秒、淡入 0.2 秒（SceneFlowData），一幀最多推進 1/30 秒（載入後頭幾幀會卡約 0.45 秒，不夾的話淡入整段被吃掉）。ESC 選單的返回休息區與重置存檔在淡出期間維持暫停，全黑時 SceneFlow 才解除暫停、換場景。直接按 Play 與重試不淡入。換場景進來時由 PlayerSpawner 直接把玩家生成在出生點（T18），SceneFlow 只負責淡入。
  - 擊敗紀錄：Boss 一倒下 BattleManager 就記進存檔（F6 也算）；T24 起改成 `ProgressRecorder.RecordBossDefeat(BattleSettings.boss)`（BossDefinition，id `oiia_cat`）並發首通獎勵。
  - 勝敗畫面：重試與「返回休息區」左右並排（x ±200、y −170），返回休息區不先確認；ESC 主選單在重新挑戰下面加「返回休息區」（先確認）；設定頁的「重置存檔」一律顯示（Nov 9 使用者決定，原本只在開發者模式開著時顯示；排在音量設定下面，開發者模式開關與「略過序章」在它下面），確定後清空存檔、從序章重新開始（`SceneFlow.ResetProfile` 載入 `SceneFlowData.prologueScene`，不看「略過序章」）。
  - 背景驗收：傳送門是 `InputSystem.QueueStateEvent` 模擬 E 鍵後反射呼叫 `Portal.Update`；選單、勝敗按鈕用反射呼叫 onClick；黑幕用 `Application.onBeforeRender` 每幀記 alpha。實際按 E、Esc 要在前景手動試。
- 角色 prefab 化與生成接線（T18）：
  - 刀盾狗 prefab 在 `Assets/Prefabs/Characters/DaoDunDog.prefab`（DaoDunDogBuilder 第一次跑時用 `AssetDatabase.MoveAsset` 從 `Assets/Prefabs` 搬過來，GUID 不變），根物件掛 PlayerRig；DaoDunDogBuilder 不再把角色放進場景，改建 PlayerSpawner 與預覽模型（`PlayerSpawnerBuilder.Build`，沿用舊 spawner 的位置與出生點清單）再建鏡頭。
  - BossArena 從頭重建的順序：Build DaoDun Dog（PlayerSpawnerBuilder.Build 會先跑 `ProgressionBuilder.EnsureAssets` 建好 GameDatabase 與刀盾狗的定義）→ Build Boss → Build Intro（會接著重建轉階段、戰鬥 UI、ESC 選單、SceneFlow、打擊回饋，每一步最後都重跑 `PlayerSpawnerBuilder.Wire`）；休息區跑 Build Hub。
  - T19 起 spawner 接的是 GameDatabase，依存檔的目前角色（`ProfileStore.CurrentCharacter`，空的或找不到時用名冊第一個）生成；`ReplaceCharacter(CharacterDefinition)` 已經能用（在目前位置生成新角色、銷毀舊的、套用數值、重新 BindPlayer），選單介面是 T21。
  - 背景驗收：Hub↔BossArena 用反射呼叫 `SceneFlow.GoToBattle`／`BattleManager.ReturnToHub`；開場跳過、鎖定、處決用反射呼叫 `CutsceneDirector.Skip`、`PlayerController.SetLockTarget`、`TryStartExecution`；換角色在 Hub 與 BossArena 各用反射呼叫一次 `ReplaceCharacter`。DeveloperMode 開場時會清掉 F2 無敵，背景驗收要等一兩秒再設 `ForcedInvulnerable`。Timeline 編輯模式預覽用 `capture_game_view --source camera` 截（Unity 在背景時 Game 視窗不重畫）。
- 數值管線（T19）背景驗收：測試修正開關用反射設 BalanceDebugPanel 的 static `testModifiersOn` 再呼叫 `ApplyTestModifiers(true)`；實際跑速是 `InputSystem.QueueStateEvent` 按住 D（不要手動 `InputSystem.Update()`，否則按鈕類動作的 WasPressedThisFrame 會被吃掉），用 `Application.onBeforeRender` 記錄最大 `PlanarSpeed`（關 5.000、開 6.000）；F12 面板用 `capture_game_view --save_path` 截圖。Boss 在背景會一直打玩家，量血量前先設 `ForcedInvulnerable`。
- 休息區場景（T20，`docs/hub-progression.md`「休息區」；選項是計畫確認過的預設）：
  - HubBuilder 照 `ScriptableObjects/Hub/HubLayout.asset` 重建：邊界折線（看不到草圖，照企劃書暫定尺寸：北邊 36 m 寬的主區、往南收窄成寬 6 m 的小路，傳送門在 (−2, −24)；照草圖調整就改 `boundary` 的點）上種第一排樹（只往外偏移），往外再種 2 排；第一排後面 `wallOffset` 一圈 BoxCollider 隱形牆（玩家可以從樹幹之間鑽到牆前，但出不去）。樹幹有碰撞，佔位模型裡會擋路的部分（小屋、村長、鐵砧與棚柱、爐子、營火堆、傳送門的柱子與光面）有碰撞，小路、圓木、石頭沒有。網格在 `Models/Hub/Meshes`（圓錐樹冠、三角屋頂，每次覆寫），材質在 `Models/Hub/Materials`（只在不存在時建立）。HubBuilder 一開始就開新場景再載入資產（`NewScene` 會卸載先載入、沒被場景引用的資產，引用會變成 null）。
  - 天色：HubAtmosphere 在 Awake 套用 HubAtmosphere.asset（天空盒 `Hub_Sky`、低角度暖色太陽、Trilight 環境光、指數平方薄霧）；營火點光源由 FireFlicker 閃爍、不投陰影（點光源陰影會擠爆陰影圖集）；鐵匠鋪爐火是固定點光源。
  - 出生點：啟動在營火旁 `Start`（`startSpawn`）、從 Boss 戰回來在傳送門前 `Portal`（`portalSpawnDistance` 5 m，面向北）。休息區不建 HUD。
  - 互動：InteractionScanner 每幀找水平距離在 `interactRadius` 內最近的站點（清單由 HubBuilder 接），InteractionPromptUI 在畫面下方顯示「按 [E] 對話／鍛造／休息／出發」（鍵名 `BindingText.FirstDisplay("Player/Interact", …)`、依 InputHintDevice 換鍵鼠或手把）；HubManager 收到 Interact（站在地上才行）打開站點：站點鏡頭優先度 0 → 20、玩家照腳本以 `approachSpeed` 走到站位點並面向站點（使用者決定：越肩與雙人鏡頭才對得準；T21 坐下也用這個點）、LateUpdate 鎖玩家與鏡頭並放開游標（ESC 選單暫停的鎖定也是 HubManager 處理）。四個站點都有站點鏡頭（傳送門那台是使用者決定加的），主體擺在畫面左半。
  - 站點面板（HubStationUI，畫面右邊）：T21–T24 營火、鐵匠鋪、村長都換成自己的介面，現在只剩傳送門的挑戰清單（T24 起照 GameDatabase.bosses 一隻一列、擊敗過的加「（已擊敗）」、下方是選到的 Boss 的說明）→ 確認 → `Portal.Depart(boss)`。返回讀 `UI/Cancel`：確認框開著時回清單，否則 `HubManager.CloseStation`（鏡頭還原、自由視角擺到玩家背後面向站點）。站點開著時（含關掉的那一幀）PauseMenuUI 不開選單，所以 Esc 只關介面。
  - ESC 選單：PauseMenuBuilder 在場景沒有 BattleManager、有 HubManager 時建休息區版（主選單只有繼續、設定、退出遊戲，T33 起加返回標題畫面；不建難度頁；PauseMenuUI 的難度、重新挑戰、返回休息區欄位留空），設定頁照舊。BossArena 的 ESC 選單 T20 重建過一次（改鍵頁多了「互動」一列）。
  - 背景驗收：按 E、Esc 用 `InputSystem.QueueStateEvent` 模擬鍵盤（按住約 0.4 秒再放開；MCP 的 `simulate_key` 送不進 Input Action），手把用 `InputSystem.AddDevice<Gamepad>` 檢查提示換成 Y；邊界是按住 W／A／S／D 各十秒左右確認停在牆內；傳送門出發與回來用反射呼叫面板按鈕的 onClick、`BattleManager.ReturnToHub`。鏡頭構圖用 `capture_game_view --save_path` 截圖確認。
- 營火與角色切換（T21，`docs/hub-progression.md`「角色系統」；選項是計畫確認過的預設）：
  - 站點的掛鉤：HubManager 打開介面時呼叫 `Interactable.Opened(rig)`、開著時每幀 `Tick(rig, arrived)`（arrived = 這一幀走到站位點）、關掉時 `Closed(rig)`；T22–T24 的站點子類別也用這三個。
  - 坐下：`Campfire` 在 arrived 後呼叫 `DaoDunDogAnimator.SetSitting(true)`（模型抬高 `sitHeight`、雙腿往前抬、手放膝上，數值在元件的「坐下」欄位），關掉時站起來。HubBuilder 把營火玩家這一邊的圓木 `SeatLog_Front` 橫放在站位點正下方（使用者決定：坐在圓木上；沒有碰撞）。鏡頭沿用 T20 的營火站點鏡頭（本來就是隔著火的近景）。
  - 已解鎖角色（使用者決定）：`CharacterDefinition.unlockedByDefault` 或存檔的 `unlockedCharacters`（`ProfileStore.IsCharacterUnlocked`／`UnlockCharacter`，之後的解鎖角色獎勵用），`CharacterDefinition.IsUnlocked` 合併兩者。刀盾狗、測試狗都是 unlockedByDefault。
  - 角色清單（Campfire）：照名冊順序列出解鎖過的角色，`developerOnly` 的只在開發者模式開著時列（沒有 Debug 程式的正式 build 一律不列）；目前角色一定列出（使用者決定：開發者模式關掉時，存檔是測試狗就照樣生成測試狗，清單裡也看得到，只是切走後就不能切回來）。開著時切換開發者模式，清單立刻更新（訂閱 GameOptions）。
  - 切換（使用者決定：點了就換，不確認）：`ProfileStore.SetCurrentCharacter` → `PlayerSpawner.ReplaceCharacter`（原位換人，HubManager 重新鎖住新角色），新角色直接坐好（`SetSitting(true, true)`），換的那一刻在角色身上放 `Prefabs/Hazards/Fx_HitSpark`（佔位的煙，Campfire 的視覺欄位）。BossArena 與重開遊戲照存檔生成，不用另外處理。
  - CampfireUI（HubUIBuilder 建，跟站點面板同位置）：「角色」「技能樹」頁籤（目前頁換底色 `tabActiveColor`），角色頁每列一個按鈕（樣板列複製、VerticalLayoutGroup 排），目前角色標「（目前）」換字色；技能樹頁見下方 T23。返回讀 `UI/Cancel` → `CloseStation`。HubStationUI 遇到營火不顯示。文字與顏色在 HubUIData 的「營火」。
  - 測試狗：`DaoDunDogBuilder.BuildTestVariant` 建刀盾狗的 prefab variant（只換材質：灰藍毛、暗紅盾面，`Models/DaoDunDog/Materials/TestDog_*` 只在不存在時建立）；Build DaoDun Dog 重建刀盾狗後會跟著重建 variant（子物件 fileID 會變，舊覆寫會斷；同路徑所以 GUID 不變）。ProgressionBuilder 建 `TestDog.asset`（id `test_dog`、developerOnly）與 `TestDogStats.asset`（建立時複製刀盾狗的數值，血量 80、跑速 6；之後在資產調），排在名冊第 2 個。裝備欄、技能樹是 T22／T23。
  - 背景驗收：打開營火用反射呼叫 `HubManager.Open`（也用 `InputSystem.QueueStateEvent` 按 E、Esc 試過一次：站在互動半徑 3 m 內才開得起來），點列用按鈕的 `onClick.Invoke`；跑速是按住 D 用 `Application.onBeforeRender` 記最大 `PlanarSpeed`（測試狗 6.000）；HUD 在 BossArena 讀 PlayerHudUI 的 healthText（80 / 80）。換角色的煙只有 0.3 秒，MCP 往返太慢截不到。`capture_game_view --save_path` 是相對 Assets 的路徑（`Temp/x.png` 會存到 `Assets/Temp`），截完要刪掉。
- 裝備系統與鐵匠鋪（T22，`docs/hub-progression.md`「裝備系統」；選項是計畫確認過的預設）：
  - 資料：`EquipmentSlotType`（項圈、護符，只有顯示名稱）、`EquipmentData`（id、名稱、說明、圖示、來源提示 `sourceHint`、欄位種類、StatModifier、PlayerEffect、可裝備角色〔空 = 全部〕）、`CharacterDefinition.equipmentSlots`（刀盾狗：項圈、護符；測試狗：護符）。GameDatabase.equipment 列出所有裝備（鐵匠鋪照這個順序），Validator 也檢查裝備的欄位種類與角色欄位裡的空格。ProgressionBuilder 建資產（數值只在建立時寫入：項圈血量 +20、護符盾反回 5 HP）。
  - 套用：PlayerSpawner 生成與換角色時 `EquipmentLoadout.Register`，把那個角色的穿戴登記成 Loadout 的 `equipment` 來源（換角色時換成新角色自己的）；只算有效的（解鎖了、欄位種類相符、角色可穿），存檔本身不改。鐵匠鋪換裝後 `PlayerSpawner.ReapplyEquipment`（重新登記 → `ReapplyStats(true)` 補滿血量、耐力與骨頭）。
  - 換裝規則：點裝備穿進第一個種類相符的空欄位，都滿了就換掉第一格；穿著的再點卸下；點左邊的欄位也是卸下。角色穿不了的（沒有對應欄位）變淡、下方寫「測試狗沒有項圈欄，不能裝備。」；未解鎖的是黑色剪影加「？？？」，下方寫來源（「來源：擊敗 OIIA 貓」）。
  - 差異預覽（BlacksmithUI 下方）：選到（鍵盤、手把導覽，或滑鼠移上去，`EquipmentCellUI.OnFocused`）的那一格，「穿上後：」或「卸下後：」列出變動的數值「名稱　前 → 後」（綠變好、紅變差；翻滾耐力消耗是 `lowerIsBetter`）與加上（＋，綠）、拿掉（－，紅）的效果名稱（`PlayerEffect.displayName`）。數值名稱、格式、顏色、文字都在 HubUIData 的「鐵匠鋪」。
  - 「新」標記：`ProfileStore.UnlockEquipment` 會標新，關掉鐵匠鋪時全部清掉（打開過就算看過；使用者確認的時機）。
  - Debug「解鎖全部裝備」（使用者確認的位置）：鐵匠鋪面板右上角的按鈕，只在開發者模式開著時顯示（沒有 Debug 程式的正式 build 沒有），F12 面板只在 BossArena 所以不放那裡。解鎖的會標「新」。T23 的「給 10 技能點」照這樣放在技能樹頁。
  - 面板（HubUIBuilder 建）：980×760，在畫面右邊（比站點面板大），左邊欄位（VerticalLayoutGroup）、右邊裝備格子（GridLayoutGroup 一列 4 格）、下方說明框；HubStationUI 遇到鐵匠鋪不顯示。改了 HubBuilder 的站點或 HubUIBuilder 要重跑 Build Hub。
  - 背景驗收：打開鐵匠鋪用反射呼叫 `HubManager.Open`，點格子用 `Button.onClick.Invoke`、選取用 `EventSystem.SetSelectedGameObject`（會觸發預覽）；盾反回血在 BossArena 用反射把 PlayerController 的 `IsBlocking` 設 true、`blockStartTime` 設成現在，再對 PlayerHealth 呼叫 `TakeDamage`（正面、canParry），結果 Parried、血量 100 → 105（沒有在背景用 Boss 的實際攻擊盾反：時機對不準）。跑 Builder 前先存場景（場景有未存的變更時 HubBuilder 會跳「場景已變更」對話框，Unity 主執行緒被擋住，CLI 只會回 Main thread operation timed out）。
- 技能樹（T23，`docs/hub-progression.md`「技能樹」；選項是計畫確認過的預設）：
  - 資料：`SkillTreeData`（每個角色一棵，`CharacterDefinition.skillTree`，可留空 → 技能樹頁顯示「○○沒有技能樹」）的節點 `SkillNode`：id、名稱、說明、圖示、花費、前置（同一棵樹的節點 id，全部學會才能學）、StatModifier、PlayerEffect、`gridPosition`（x = 欄、y = 列，0 在最上面）。ProgressionBuilder 在樹是空的時候寫入節點（之後在資產調）：刀盾狗照企劃書 5 個節點共 7 點（左欄 堅韌 → 鐵壁 → 盾反專精，右欄 輕盈 → 骨頭收藏家）；測試狗是計畫自訂的小樹：疾風（跑速 ×1.1，1 點）→ 厚毛（最大血量 +15，1 點）。Validator 檢查每棵樹的節點 id（空、重複）、前置（不存在、自己、成環）與格子座標重複；節點 id 也算進「檢查通過：N 個 id」。
  - 規則（`SkillTreeLoadout`）：狀態是 已學／可學／前置不足／點數不足；學會扣池子的點數。重置（營火免費）清掉目前角色學過的節點，退回的是存檔記的 `spent`（學的時候實際付的點數，之後改資產的花費也不會多退少退）。點數池全帳號共用、已學節點各角色分開記。
  - 介面（CampfireUI 技能樹頁）：T23 起整個營火面板跟鐵匠鋪一樣 980×760（角色頁也跟著變大）。上方一排是「重置」、開發者模式的「給 10 技能點（Debug）」、右上剩餘點數；左邊節點依 `gridPosition` 排（大小與間距 `HubUIData.skillNodeSize`／`skillNodeSpacing`，整組水平置中），前置連線是旋轉的細 Image、只畫在兩格的邊之間（前置學過時亮）；節點學過亮（填 `skillLearnedColor`）、可學有外框、不能學整格半透明（點了照樣看說明）。右邊說明框：名稱、狀態（需要先學○○／技能點不足，紅字）、說明、「學習後：」數值差異（`Campfire.PreviewNode`，含裝備的值）與「學習」按鈕（使用者決定：按下就學，不另外確認；不能學時停用）。「重置」先跳不透明的確認框（退回幾點），返回鍵先關確認框。節點只在被選到（點擊、導覽）時更新說明，不像鐵匠鋪滑鼠移上去就選（從節點移到「學習」的路上會經過別的節點）。圖示欄位有接才顯示，目前沒有佔位圖示。文字與顏色在 HubUIData 的「技能樹」。
  - Debug「給 10 技能點」：`Campfire.debugSkillPoints`，只在開發者模式開著時顯示（沒有 Debug 程式的正式 build 沒有）；實際發點數（首通、任務）是 T24，用 `ProfileStore.AddSkillPoints`。
  - 背景驗收：打開營火用反射呼叫 `HubManager.Open`，切頁、學習、重置、確認框都是按鈕的 `onClick.Invoke`，選節點用 `EventSystem.SetSelectedGameObject`；骨頭上限在 BossArena 讀 PlayerHudUI 的 `bones` 長度（4）。改了 CampfireUI 這類腳本時不要在 Play 模式中讓 Unity 重新編譯：重載後沒序列化的欄位會變 null（BossTelegraphFlash 每幀丟 ArgumentNullException），要先停止 Play。
- 村長任務與首通獎勵（T24，`docs/hub-progression.md`「村長與任務」「獎勵」；任務名稱「轉暈那隻小笨貓！」與「接受／再想想」是使用者決定的，其他是計畫確認過的預設）：
  - 獎勵：`RewardData`（技能點 ×amount／解鎖裝備／解鎖角色）由 `ProgressRecorder.Grant` 發：技能點走 `ProfileStore.AddSkillPoints`、裝備走 `UnlockEquipment`（會標「新」）、角色走 `UnlockCharacter`。OIIA 貓首通：技能點 ×3、厚皮項圈；任務：技能點 ×2、反擊護符（只在 ProgressionBuilder 建立資產時寫入，之後在資產調）。
  - 首通：BattleManager 在 Boss 倒下時呼叫 `ProgressRecorder.RecordBossDefeat`，回傳這次發的獎勵放進 `BattleResult.firstClearRewards`；BattleResultUI 在勝利那一組按鈕下面開「首次擊敗獎勵」一區（BattleUIBuilder 建的 `Victory/FirstClear`，文字、顏色、高度在 BattleUIData），不是首通或失敗都不顯示。
  - 任務狀態（`QuestState`）由存檔算：已完成 → 已接且目標達成（存檔擊敗過那隻 Boss，接任務前就打贏也算）是可回報、否則進行中 → 沒接時看過開場劇情且前置任務都完成是可接、否則未開放。村長照 GameDatabase.quests 的順序挑：可回報 ＞ 可接 ＞ 進行中 ＞ 閒聊（HubStoryData.idleLines）。回報時一打開就先發獎勵並存檔（中途 Esc 也不會漏），再講回報對白，最後補一句「（獲得：…）」；可接的講完顯示任務名稱、說明、獎勵與「接受／再想想」，接受後村長再講 `questAcceptedFormat` 與任務的 `acceptedLines`（傳送門在哪裡）；再想想或在選項時按 Esc 先講 `HubStoryData.declineLines` 再關，維持可接（序章修正 I）。
  - 頭上的標記：有可回報「?」、有可接「!」（VillageChief.OnMarkerChanged，Start 時也送一次）；QuestMarkerUI 用 Main Camera 把村長的 `MarkerAnchor`（兜帽上方，約 2.2 m）投到畫面上浮動，站點介面開著時藏起來。
  - 開場劇情：存檔沒看過（`storyIntroSeen`）時，HubManager 在 Start 後 `HubStoryData.introDelay` 秒（期間已鎖輸入）呼叫 `VillageChief.BeginIntro`，再照一般站點打開村長；村長直線走到玩家面前（不避障，穿過東西），走的路上 `Interactable.ReadyToTalk` 是 false：HubManager 先不切站點鏡頭、自由視角擺到玩家背後看著村長、玩家站著面向他。走到後村長的站位點剛好在玩家腳下，他的站點鏡頭（子物件）就是雙人鏡頭；講完開場對白（關掉時才記看過）開放第一個任務，村長走回原位（路上也能找他講話，講話時停下）。從營火旁的 Start 出生時，村長會站在營火的圓木旁邊，身體跟圓木有一點重疊（佔位，之後要的話調走過來的方向）。
  - 對話框（DialogueUI，HubUIBuilder 建在畫面下方，大小、位置、逐字速度在 HubUIData 的「村長的對話框」）：前進讀 UI/Click、UI/Submit（Enter、手把 A）與 Player/Interact（E、手把 Y），字還在跑時先顯示全文；對話開始那一幀的按鍵不算。返回讀 UI/Cancel。
  - 背景驗收：刪掉 `save.json` 後進 Hub 的 Play 模式看開場；E、Enter 用 `InputSystem.QueueStateEvent` 模擬（`Teleport` 到村長或傳送門的 `StandPoint` 再按 E），傳送門確認框的「出發」用 `onClick.Invoke`，Boss 用 `BossHealth.DebugSetHealth(0)`（F6 的做法）、`BattleManager.Retry`／`ReturnToHub` 用反射。Input System 的 `editorInputBehaviorInPlayMode` 是 PointersAndKeyboardsRespectGameViewFocus：Game 視窗失去焦點後（換過幾次場景之後發生過）模擬的鍵盤事件就不再觸發任何 Action（`Keyboard.current` 的狀態有變），這時改用反射呼叫（例如 PauseMenuUI 的 `Open`／`Close`）。
- 狂戰貓（T35–T46）還沒在前景玩過，全部只用背景腳本驗收：手感、預兆看不看得懂、鏡頭與聲音要照 `docs/playtest-checklist-berserker-cat.md` 在前景確認。程序化姿勢、所有音效都是佔位（模型 Dec 24 換成正式的，見「狂戰貓的模型」）；月光區的紅色微塵、全樂團重拍、Boss 躍上刀月的剪影沒做。傳送門 Dec 4 起照常列出，擊敗 OIIA 貓才解鎖（見下方「入口」）。T46 的模擬打鬥（熟練腳本）通關約 3:20–3:50，比目標 5:00–6:00 短，處決占 Boss 血量約 2/3；血量 2400 與失衡值先不改，等前景試玩。狂嵐旋斬一圈打中後下一圈仍落在受擊後無敵裡（使用者決定維持）。連段 10–12 照權重很少出現（第二階段每 120–800 次連段一次）。
- 測試木樁 `TrainingDummy` 已經在 T3 從場景移除（程式與 `TrainingDummyData.asset` 還在 `Scripts/Debug`、`ScriptableObjects/Debug`）。要練格擋或盾反時用 Tools > Debug > Build Training Dummy 重建，它會自己加進 PlayerSpawner 的鎖定清單；正式 build 前要刪掉物件，否則會變成 Missing Script。

## 戰鬥預兆與互動回饋（T26 驗收補充，Oct 27）

- 後續所有 Boss／戰鬥敵人的攻擊都沿用 OIIA 貓的紅白分類：白色預兆可格擋（能否盾反依招式資料）；紅色預兆不可格擋、不可盾反，提示玩家閃避。角色外觀、種子本體或場地氣氛的顏色不代表攻擊分類。
- 預兆閃光、地面範圍與填充進度、預兆音效、實際 `DamageInfo.canBlock`／`canParry` 必須使用同一段攻擊的設定，提示填滿對齊判定開啟。多段招式逐段處理；中途改成不可格擋時，該段同步改紅光與音效，不能只看整招的初始設定。招式取消、頭暈或清場立即收掉未完成預警。
- 玩家與 Boss 的攻擊、命中、受擊、格擋、盾反及成功閃避，每一類都必須有對應的可見特效與音效；佔位資產也必須實際接線，不能只有空欄位或單純 Log。優先重用 OIIA 的 `PlayerFeedback`、`BossHitFeedback`、`BossDamageFeedback`、`BossImpactFeedback`、`FeedbackEmitter` 與 `CombatFeedbackData`。
- 格擋沿用藍色、盾反沿用金色、成功閃避沿用綠色回饋。空滾與真正避開攻擊分開：只在有效攻擊窗內受到威脅且成功避開時播放成功回饋／計教學次數，同次攻擊或同次翻滾避免重複播放，不把距離外空滾或強制無敵冒充成功。
- 回饋以事件與實際 `HitReport`／攻擊結算結果驅動；VFX／SFX 不反向決定傷害或教學完成。新增玩法參數仍放 SO，保留既有盾反停頓規則，不因新增回饋自行添加其他畫面停頓或改戰鬥數值。
- 小樹精的 `SaplingMode.Attack` 是白色格擋訓練，`SaplingMode.DodgeAttack` 是紅色閃避訓練；T27 必須依步驟切換模式。T28／T29 新招、衍生危害物件與召喚物也須遵守上述分類與 VFX／SFX 驗收。

## 序章修正 A–C 之後的規則（Oct 29，`docs/prologue-fix-list.md`）

- 成功閃避只在被打方結算一次：`Core/IDodgeable`（玩家的 `PlayerHealth` 實作）。翻滾無敵中被打到（Evaded）由 PlayerHealth 自己算；攻擊方只在「目標在範圍裡翻滾（`Hurtbox.Dodger.IsDodging`）、判定窗結束沒打中」時呼叫 `NotifyNearMiss`。強制無敵、受擊後無敵、倒下不算，同一次翻滾只送一次 `PlayerHealth.OnDodgeSucceeded`；綠色火花、閃避聲（PlayerFeedback）與教學計次（TutorialDirector）都訂閱它。攻擊方不再自己判斷無敵種類，也不經上層灌翻滾狀態（`BossController.TargetRolling`／`TargetDodgeEligible`、`TrainingSapling.SetTargetRolling` 已刪）。
- 命中火花（`BossHitFeedback`）只認 `Boss/IHitReportSource`（`OnHitReported`）：BossController、TrainingSapling、DaisyMentor 都實作，欄位名稱沿用 `boss`（OIIA 的 prefab 與 BossBuilder 不用改）。BossHitFeedback 不畫 Evaded（綠色在玩家那邊）。新的攻擊角色實作這個介面，照 `PrologueActorsBuilder.WireHitFeedback` 複製 OIIA 的設定，不另開特例。
- 玩家的可見回饋都在角色身上的 PlayerFeedback（三個場景、換角色都一樣）：刀光 `Fx_DogSlash`／`Fx_DogSlashHeavy`（HazardBuilder.BuildExtraFx 建，輕攻擊每段換傾斜與大小、重擊與處決由上往下）、成功閃避的綠色火花；CombatFeedbackBuilder 接到角色 prefab。不要在場景物件上補角色的表現。
- `LockOnTarget` 自帶構圖：`aimPoint`（鏡頭看的點）、`markerPoint`（鎖定菱形與處決標記，空的用 aimPoint）、`framingRadius`、`lockOnPitch`（預設 12°）、`lockOnDistance`（0 = 鏡頭原本的距離）。CameraController 鎖定時平滑轉到目標的俯仰與距離，解除時自由視角回到鎖定前的俯仰。大樹守衛的值在 `GuardianBattleData`（看樹幹中段、標記在樹洞），小樹精的在 `TrainingSaplingData`（看身體中心、32°），由 `GuardianBuilder.WireLockFraming`／`PrologueActorsBuilder.WireLockFraming` 寫入。不要在鏡頭或場景路徑上寫特例。
- 大樹守衛的地面預兆用共用的 `GroundTelegraph`（`Prefabs/Hazards/GroundTelegraph`）：AreaStrike 執行時複製幾份當主範圍、環波前方預警帶（`ShowLead`）與安全圈；紅、白、安全區綠讀 `TelegraphPaletteData`（見下方 D＋F）。填色一律由攻擊源往外推，填滿那一刻開判定；範圍裁切在場地內。
- 多段招在招式預兆開始時就把每一段畫出來、依序填滿，段與段照 `interval`；只有每段開預兆時才鎖玩家或重新瞄準的段（藤蔓連砸最後一條、樹根突刺／追獵）邊打邊畫，預兆長度用 `GuardianMoveData.warning`，不得低於該階段的預兆下限（一階段 0.4、二階段 0.3 秒）。不要拿段與段的間隔充當預兆。
- 守衛招式的衝擊音效照表現樣式：`BossImpactKind.VineStrike`／`LeafBlade`／`RootBurst`／`SeedBlast`／`Summon`（`CombatFeedbackData` 同名欄位，PrologueAudioBuilder 合成佔位音，CombatFeedbackBuilder 一起填）。新招要有自己的聲音就加 BossImpactKind，不要借 OIIA 的。
- 萬根齊發的安全圈找不到時逐步放寬（可走到 → 整個場地 → 不檢查路徑 → 玩家位置），一定會放出、一定會結束，只留 Warning，不再 `SuspendCombat`。
- 小樹精預兆開始後 `TrainingSaplingData.telegraphTrackTime`（0.5 秒）還會轉向，之後鎖住方向，判定照鎖住的方向打。
- 舊的 `GuardianTelegraph.shader`、`AreaTelegraph.mat`、`AreaQuad.asset`、`Battle/TutorialPlayerVisual`、`PrologueLayoutData.lockOnPitch`、`TutorialBuilder.ApplyLockOnCamera` 已刪。

## 序章修正 D＋F 之後的規則（Oct 29，`docs/prologue-fix-list.md`）

- 預兆分類色只有一份：`Core/TelegraphPaletteData`（`ScriptableObjects/Feedback/TelegraphPalette.asset`；地面的白、紅、安全區綠，模型閃光的白、紅）。GroundTelegraph、BossTelegraphFlash、TrainingSaplingVisual、TrainingDummy 都只引用它，不自己存顏色；新的預兆元件也接這份（`CombatFeedbackBuilder.EnsureTelegraphPalette`／`WireTelegraphPalette`）。
- 同一個值只存一份：守衛的名字與轉階段台詞在 `GuardianBattleData`（guardianName、phase2Line），菊花的名字在 `TutorialData.speaker`，轉階段推開的距離在 `PrologueCutsceneData.pushRadius`；演出的視覺值（暗紅天色的飽和度與濾色、景深、樹冠枯萎、衝擊波厚度）都在 `PrologueCutsceneData`，`Cutscene/PrologueCinematicStage` 不寫死。
- 序章只走正式演出：教學結尾鑽回 → 登場 Timeline → `GuardianPhaseController.StartBattle`；活過萬根齊發 → `GuardianPhaseTwo.OnTransitionPresentationRequested` → 轉階段 Timeline → `CompleteTransition`；結局由 `PrologueOutcome` 要求、`PrologueCutsceneFlow` 播完才提交。T29 的暫代轉場、暫代勝利、`startAfterTutorial` 與 `ProfileStore.MarkPrologueDone` 已刪。
- Timeline 的提示點是 enum：`Cutscene/CutsceneCueMarker.kind`（`CutsceneCue`，往後加、不要插在中間），`CutsceneDirector.OnCue`／`JumpToCue` 都用 enum，不比字串。
- 輸入鎖仲裁：`Progression/InputLockArbiter`（原 PrologueSession）。休息區與序章的每個流程用自己當 owner 上鎖、放開游標，暫停與換場景由它自己鎖；HubManager 只走這一條路。BossArena 仍由 BattleManager 自己上鎖（D7 只改休息區與序章，使用者決定）。開發者模式的「略過序章」在序章裡由 SceneFlow（`prologueSkippable`）處理，從標題畫面載入存檔時由 `SceneFlow.EnterProfile` 處理。
- 開機分流：T33 起是標題畫面選好存檔欄位後的 `SceneFlow.EnterProfile`（原本的 Boot 場景、`Progression/BootRouter`、`BootBuilder` 已刪）。Hub 不再有 startupContents／備用黑幕相機，`ProfileStore.TakeLaunchRouting` 已刪。
- `PlayerRig.HurtCollider`／`BodyRadius` 給上層交給 Boss（`BossController.TargetHurtbox`／`TargetBodyRadius`），不要從玩家身上 GetComponentInChildren。
- 種子炸彈是可格擋、不可盾反（使用者決定，`SeedBomb.asset` 的 canParry 0）。
- 序章 UI：自損白段是 Builder 建好的 `ResourceBar.loss`（`BattleUIBuilder.AddSelfCostSegment`，顏色 `BattleUIData.selfCostColor`）；守衛血條滑入沿用 BattleUI 的緩動與 `BattleUIData.bossBarSlideTime`／`bossBarSlideDistance`（守衛的 BattleUIData 是 0.5 秒、180）；序章勝利畫面只有一顆按鈕時放在 `BattleUIData.singleButtonX`。
- 全力外觀（`GuardianFullPowerVisual`）由上層呼叫 `SetFullPower`（轉階段的 Power cue、`GuardianPhaseTwo.CompleteTransition`），裂縫的底色與 Emission 一起換；自損播 `CombatFeedbackData.barkPeel`。
- 開發者工具（F）：
  - Battle 層的 `IBattleDebugTarget` 是 Debug 工具認得的唯一戰鬥流程入口：BattleManager（OIIA）與 PrologueCutsceneFlow（大樹守衛）各自實作。BossDebugTools 與 BalanceDebugPanel 的 `battle` 欄位接它；Debug 程式不直接呼叫 Retry、DebugSetHealth 這類流程。
  - 每個 Boss 戰場景一個 `DebugTools` 物件、一個 DeveloperMode，由 `Editor/DebugToolsBuilder`（Tools > Debug > Wire Debug Tools）建立與接線；GuardianBuilder、GuardianPhaseTwoBuilder、TutorialBuilder、PrologueActorsBuilder 結束時會跑，BossArena 由 PauseMenuBuilder.Wire 呼叫 `WireDeveloperMode`。不要在各 Builder 自己建 DeveloperMode 或 Debug 工具。
  - Debug 按鍵直接讀 `Keyboard.current`，不放進 Input Actions（`Player` map 裡的 Debug 動作已刪）。按鍵表（兩場戰鬥意義相同）：

    | 按鍵 | OIIA 貓（BossArena） | 大樹守衛（Prologue） |
    | --- | --- | --- |
    | F1 下一階段 | Boss 血量設成下一階段門檻 + 1 | 還沒開戰：略過教學與登場直接開戰；一階段：放萬根齊發（頭暈、處決中等結束）；萬根中：中止萬根、進轉階段演出 |
    | F2 玩家無敵 | 切換 | 切換（菊花藤蔓抽打照樣打得到） |
    | F3 指定下一招 | 依序切換 | 依序切換，萬根齊發也在清單裡（走一階段的萬根流程） |
    | F4 面板 | Boss 面板（右上） | Boss 面板（多階段計時、血量鎖、自損）＋序章面板（左邊玩家狀態下面：跳到教學第 N 步、直接完成教學、略過登場開戰、從守衛戰開始重來） |
    | F5 重新挑戰 | `BattleManager.Retry` | 重新載入序章（從教學開頭） |
    | F6 Boss 血量歸零 | 勝利 | 越過一階段血量鎖，接勝利演出 |
    | F7 玩家倒下 | 失敗 | 接擊倒演出 |
    | F8–F11 | —（狂戰貓：F8 架式、F9 肢體提示、F10 動作，T36；F11 對玩家打一下測試受擊反應、Shift+F11 換等級，T38） | F8 小樹精模式、F9 菊花抽打、F10 菊花巴掌、F11 小樹精無敵 |
    | F12 平衡面板 | 照舊 | 多守衛流程（Boss 頁）、守衛招式的段數／間隔／預兆（招式頁）、小樹精與菊花（教學頁）；每場紀錄記一階段、萬根齊發（活過沒有）、轉階段、二階段 |

  - 序章的 F12 面板經 InputLockArbiter 上鎖（`inputLock`），複本機制照「平衡面板」：`extraRoots` 是守衛流程與教學角色的根物件，GuardianBattleData／TrainingSaplingData／DaisyMentorData 也換成複本。「從守衛戰開始重來」用 PrologueDebugTools 的 static 旗標（Debug 例外，進 Play 時清空）。
  - 面板位置：Boss 面板右上、玩家狀態左上（10–340）、序章面板在左邊 350 以下；F12 開著時蓋在最上面。
- Builder 選單（D5）：Build 與 Validate 兩類，名稱不帶任務編號。序章從頭重建的順序：Tools > Prologue > Build Prologue（會接著跑 Build Teaching Actors → Build Tutorial →〔有二階段資產時〕Build Guardian → Build Guardian Phase 2 → 演出接回 → Wire Debug Tools）→ Tools > Prologue > Build Cutscenes（第一次建演出或改了演出時）；只改守衛就跑 Build Guardian（會接著補二階段、演出與 Debug 工具）。檢查跑 Tools > Prologue > Validate Prologue（只查接線，不查玩法數值）。標題畫面是 Tools > Title > Build Title（T33 起取代 Boot 場景）。
- 背景驗收（D＋F）：F 鍵用反射呼叫 BossDebugTools 的 `NextPhase`／`CycleForcedMove`／`DefeatBoss`、BalanceDebugPanel 的 `SetOpen`、PrologueDebugTools 的 `RestartAtBattle`，教學跳步用 `TutorialDirector.DebugJumpToStep`／`DebugComplete`。守衛在背景幾秒就會打倒站著不動的玩家，開戰後先設 `ForcedInvulnerable`。**F6 勝利會寫進真的存檔**（OIIA 首通、序章結局），背景測試前先備份 `save.json`，測完還原。

## 序章修正 G＋H＋I 之後的規則（Oct 29，`docs/prologue-fix-list.md`）

- 教學的台詞、每句的動作與鏡頭都在資產：`TutorialLine` 有 `gesture`（菊花，`Boss/DaisyGesture`）、`saplingGesture`（小樹精，`SaplingGesture`）、`shot`（這句的鏡頭，None = 雙人鏡頭）、`after`（說完執行的動作）、`cueShot`（動作期間的鏡頭）；空白台詞不開對話框、只執行動作。`TutorialCue` 往後加：Demo（小樹精照這一步的紅／白示範甩一次，`TrainingSapling.Demonstrate`，不開判定、不計閃避）、ShowBars（切標靶模式讓量條出現）、Rumble（地鳴，`TutorialData.rumble`、`rumbleTime`）；GiveBone 改成 `DaisyMentor.TossBone`，骨頭飛到才給、送 `TutorialDirector.OnBonesGranted`（TutorialHudUI 叫 PlayerHudUI.FlashBones，只有序章教學會閃）。劇本初版在 `TutorialBuilder.ApplyScript`（資產建立時跑一次，之後在資產調）。
- 教學是七步（Nov 20 使用者加入鎖定，排在啃骨頭與閃避之間）：`TutorialCondition.Lock` 在玩家鎖定小樹精（`OnLockTargetChanged`）時計次，步驟開始時 TutorialDirector 先 `ClearLockTarget`。步驟資產照順序編號（`03_LockOn` 起往後挪，用 `AssetDatabase.MoveAsset` 改名、GUID 不變），Validate Prologue 檢查七步、第 3 步是鎖定、第 4／5 步是紅／白。
- 開始對話的站位（Nov 20 使用者加入）：在小花身邊按互動鍵後 TutorialDirector 先進 `Positioning`、鎖輸入，用 `ScriptedMoveTo` 以小花為圓心同時收半徑與角度（繞著走、不穿過她）走到 `TutorialData.talkAngle`／`talkDistance`，到了（或 `talkMoveTimeout` 逾時）才面向小花播開場對白；雙人鏡頭同時改成刀盾狗右後方 2.6 m、看兩人中點（`TutorialStaging.asset` 的 TwoShot），狗不再擋住小花。
- 教學對白鏡頭：`Cutscene/TutorialStage`（Tutorial 底下兩台 CinemachineCamera 輪流，優先度 `TutorialStagingData.priority`）依 `TutorialStagingData` 的框架（原點 anchor、前方 frameFrom → frameTo）在 Show 那一刻擺好；開放操作時 Release 並 `CameraController.ResetBehind` 面向小樹精；鑽回交給登場 Timeline 前也 Release。新的鏡頭種類加在 `TutorialShot` 最後、資產補一列。
- 序章開場：`PrologueCutsceneFlow.Start` 先播 `PrologueOpening`（`PrologueCutsceneData.openingDuration`；MoundPeek cue 讓菊花 `Peek`：只有菊花 prefab 的土包鼓起、噴土，小花模型不出現），播完（或被中止）才 `TutorialDirector.StartApproach`。有接演出時 PrologueCutsceneBuilder 把 `TutorialDirector.autoStart` 關掉、`roarSource` 接守衛本體；沒接演出時教學在 Start 自己開始。守衛腳下一圈輻射狀的地裂（`BaseCracks`，美術 Phase 2 起取代原本破土前的伏筆裂縫，使用者決定：沒有守衛時不出現）由 PrologueCinematicStage 每幀跟著守衛模型開關（模型由 Rise 與 GuardianPhaseController 開關）。
- 守衛伏筆的聲音：地鳴與處決後的低吼由 Tutorial 物件上的 FeedbackEmitter 播（`TutorialData.rumble`／`distantRoar`／`boneToss`，佔位音 Tremor、Roar、Toss 由 TutorialBuilder 只填空欄位）。巴掌不加慢動作（使用者決定，不加盾反以外的畫面停頓），改用特寫與軀幹條閃白（TrainingSaplingHudUI）。
- 村長交接（I2，使用者決定）：開場（擊倒版／勝利版／沒有序章結果）講完，`VillageChief.CompleteIntroDialogue` 記看過並回傳可接的任務，HubDialogueUI 接著 `VillageChief.Offer` 講任務說明，講完問「接受／再想想」。三種開場的最後一句只負責引出任務，怪貓與雷雨的說明只在 `QuestData.offerLines`，不要在開場重講。互動提示依頭上標記換動詞（`HubUIData.chiefNewQuestVerb`／`chiefTurnInVerb`，InteractionPromptUI 訂閱 `VillageChief.OnMarkerChanged`）；村長在原位、有標記時轉身看 `HubStoryData.greetRadius` 內的玩家（VillageChief 是 IPlayerBinding）。
- 鎖定標記 `LockOnMarkerUI.executionMarkers` 是清單，任一個處決標記顯示時藏起菱形（序章有小樹精與大樹守衛兩個）。Build Tutorial、Build Guardian 結尾都呼叫 `BattleUIBuilder.WireAllExecutionMarkers` 重接，哪個先重建都一樣（BossArena 的 Build Battle UI 只接自己那一個）；Validate Prologue 檢查數量與場景裡的處決標記相同。
- 背景驗收（G＋H＋I）：教學用 `EditorApplication.update` 掛一個驅動，反射呼叫 `BeginStory`、`AddProgress`，對白用 `DialogueSession.Advance`；休息區先備份 `save.json`，改成 `prologueDone: true`、`storyIntroSeen: false`、`prologueResult` 1／2，HubDialogueUI 的按鈕用 `onClick.Invoke`，重開村長用反射呼叫 `HubManager.Open`。驅動晚於對話開始掛上時要先 `DialogueSession.PublishState()`。**進 Play 結束時 ProfileStore 會寫回 `save.json`**，測完一定要還原備份。

## 序章試玩回饋之後的規則（Oct 29，`docs/prologue-fix-list.md` 的 J）

- 登場前藏著的角色不能露出地面：守衛模型在 Rise 之前是關著的，小花在 Hidden／Peek 時模型關著（Peek 只動土包）。伏筆物件只放貼地的東西，不放長得像角色部位的模型。
- 小樹精有實心碰撞（照 OIIA 貓：根物件的 kinematic Rigidbody＋CapsuleCollider，Default 層），大小在 `TrainingSaplingData.bodyRadius`／`bodyHeight`，由 PrologueActorsBuilder 寫入；`TrainingSapling.bodyCollider` 只在場上時開著（處決命中後要等 Defeat 才關）。重建小樹精 prefab 後要跑 Build Guardian Phase 2，召喚池小樹精的覆寫才會接回（Validate Prologue 會擋）。
- 環形攻擊可以分段：`AttackArea.segments`／`segmentPhase`（世界角度，0 = 北、順時針）／`segmentHalfWidth`，判定、`GroundTelegraph.SetSegments` 的地面預兆與 AttackAreaFx 的根刺共用同一組角度，看到的空隙就是打不到的空隙。樹根環障每圈的刺數、刺半徑、錯開比例在 `RootRingData`。
- 手寫 Shader Graph JSON 加節點時，節點 id 一定要加進 graph 的 `m_Nodes`：沒登記的節點連同它的連線會被丟掉，Custom Function 的那個輸入只會收到槽的預設值（C1 的 `Field`、`Hole0..2` 就是這樣一直是 0）。改完用 `ShaderGraphImporter.GetShaderText`（反射）看產生的程式碼，確認呼叫 Custom Function 時傳的是 `_Property_…` 而不是 `float4 (0, 0, 0, 0)`。

## 美術改造 Phase 1 之後的規則（Oct 30，`docs/Art/ART_STYLE.md`）

- 序章的天色（主光、漸層天空、環境光、霧）都在 `PrologueLayoutData`，霧色也是天空的地平線色；改完跑 Tools > Prologue > Apply Atmosphere（原地更新場景裡的主光與 Volume，不重建；Build Prologue 也走同一個函式）。後處理是兩層全域 Volume：`BaseVolume`（優先度 0，`VP_LowPolyBase`）與 `AfternoonVolume`（優先度 1，序章自己的覆寫）。
- 序章演出的 `PresentationVolume` 只放景深（Validate Prologue 會擋 Vignette／ColorAdjustments）：暗紅天色與暗角由 `PrologueCinematicStage` 在 Awake 另建兩層 Volume，權重 = 進度，從基礎後處理漸變到演出值，平常不覆寫基礎值。`PrologueCutsceneData.battleVignette` 因此是暗角層的權重（0.22 ≈ 改之前的暗角 0.34）。
- 測試時不要讀 `Volume.profile`（getter 會複製 profile，元件之後改的值就不再生效），用 `sharedProfile`。

## 美術改造 Phase 2 之後的規則（Oct 30，`docs/Art/ART_STYLE.md`「序章」）

- 序章的佈景（地面、森林、草叢、道具、遠山）由 `PrologueSceneryBuilder` 照 `PrologueLayoutData` 的「佈景」與 `visualSeed` 建立：Build Prologue 會跑，只改佈景時跑 Tools > Prologue > Build Scenery（原地重建 Level 底下的 Ground、Forest、Vegetation、Mountains 並存檔，不動其他物件）。Phase 1 的風格切片工具與 `StyleSlice` 物件已刪。
- 玩法尺寸不變：牆內地面是 y = 0 的平面（地面網格本身就是 MeshCollider），前 3 排樹的位置與樹幹碰撞照舊；道具只放在牆外、沒有碰撞，空地中央 `grassInnerRadius`（13 m）內只放 16 cm 以下的短草與三葉草（`LawnGrass`；高的會蓋住地上的攻擊提示），出生點與教學角色周圍 `actorClearance` 內不放草與道具。
- 草叢用 `Core/InstancedScatter`（GPU Instancing，一區一個元件，只存位置、朝向、縮放），不要改回合併網格或一叢一個物件（合併網格是 23 MB 的文字資產）。材質 `M_Palette_Foliage` 要開 GPU Instancing。
- 離牆內緣 3 m 內的樹只用樹冠高的種類（`EdgeTreeKinds`）：隱形牆把鏡頭擋在牆邊，針葉樹的低枝片會把鏡頭包住。
- 地面的色格用 `ArtTools.PaletteUV("組名.l/m/d")`（讀 `Art/Blender/palette/palette.json`），Builder 程序產生的網格要上色時都走這個。
- Build Prologue 會重建菊花、小樹精、大樹守衛的 prefab（fileID 會變），commit 時要和場景一起進版控，否則場景裡的覆寫會斷。
- 聖地（Dec 23，使用者決定，`Level/Grove`，模型 `Art/Blender/assets/env/SM_Grove.py`）：六塊石碑、六棵老樹、訓練場的舊木樁與木劍架、花師的花圃，位置都在 `PrologueLayoutData` 的「聖地」。**都站在隱形牆外、沒有碰撞**，周圍與南邊小路上的樹由 `NoTree` 空出來；場內只有花圃（貼地、走得過去）。正北不種老樹：登場時守衛的樹枝角要襯在天空上。
- 石碑刻「拉米精靈體」：北邊兩塊由右往左讀「萬根齊發　綠圈可避」是守衛大招的攻略，不要搬離北邊；字在 `SM_Grove.py` 的 `VERSES`，新的字先補進 `lami_elf/glyphs.json`。字用守衛符文的材質 `Crack.mat`，教學時暗、守衛醒來時亮。
- 氣氛（Dec 23，`Level/Ambience`，`Cutscene/GroveAmbience`）：教學時是光束、花粉、蝴蝶，守衛戰換成枯葉與火星；`PrologueCinematicStage` 的 Darkness 通道驅動它，兩邊的 Builder 都會用 `PrologueSceneryBuilder.WireAmbience` 接上。
- 地面的小路、花圃周圍、踩禿的地方只由 `PrologueSceneryBuilder.DirtDistance` 決定，草也照它避開；泥土不描深色的邊（樹影裡會像地裂，跟守衛腳下的地裂混在一起）。
- 守衛的地刺（Dec 23）：`AttackAreaFx` 用樹根模型 `SM_RootThorn` 合成一張網格（`Models/Guardian/Meshes/RootThorn.asset`，底部半徑 1、高 1，判定寬度就是縮放），升起與淡出用整體高度縮放，不要每幀重建。改了模型跑 Build Guardian，或只呼叫 `GuardianBuilder.RefreshAreaFx`。
- 序章的飽和度在 `PrologueLayoutData.saturation`（寫進 `AfternoonVolume`）。

## 美術改造 Phase 7 第一輪之後的規則（Nov 5，`docs/Art/ART_STYLE.md`「競技場」）

- OIIA 貓的正式模型 Dec 25 完成，見「OIIA 貓的模型」。
- 競技場的暗林佈景由 `ArenaSceneryBuilder` 照 `ArenaData` 的「佈景」建在 `Arena/Scenery` 底下（`forestScenery` 開著時 Build Arena 最後會跑；只改佈景跑 Tools > Arena > Build Scenery，原地重建並存檔，不動 `Generated`）。
- 玩法物件照舊在 `Arena/Generated`：外牆 `PodiumWall`、門與門柱（`ArenaWall` 層）、地板的碰撞都在，只是 MeshRenderer 關掉；佈景不加任何碰撞（鏡頭 Deoccluder 撞的是 Default 與 ArenaWall）。不要把佈景模型改成有碰撞，也不要刪 `Generated` 裡關掉外觀的物件。
- 撞牆圈模組的內面不能伸進場地（模型的 z = 0 是內面，Builder 放在半徑 `radius` 再往外退 0.15–0.4 m）；地板小件只高出地面約 3 cm，玩家直接走過。
- 外圍的樹石（Dec 23 重做）：撞牆圈四種（古圍牆、巨根、斜岩片、倒木）、扭曲巨樹、雷劈的樹、入口共用 `Art/Blender/lib/forest_kit.py`。樹冠在模型裡一律往 +X 倒，Builder 用 `WindYaw` 轉到雨飄的方向，改風向時一起改；雷劈的樹位置寫在 `ArenaSceneryBuilder.StruckTrees`（入口與石柱之間，不要放在入口後面，會被門擋住）。松樹、枯樹、小石頭、灌木跟序章、休息區共用，沒有動。
- 開場第 1 鏡在場外繞：`ArenaData.introCameraArc`（鏡頭繞的角度）、`introCameraRadius`、`introCameraHeight` 描述它的路徑（樹不種在路徑 4 m 內），`introSightArc` 是看得到狗的那段（擋住視線的樹不種）。改了開場鏡頭的位置要一起調。入口後方另外補種幾棵（入口兩側沒有撞牆圈模組）。
- 競技場的霧在 `AtmosphereData`（兩組外觀的 fogColor、fogDensity），由 `ArenaAtmosphere` 跟著暴風進度套用；場景的 RenderSettings 霧是關的（編輯模式看不到霧）。
- 天氣（Dec 23，第二輪）：`ArenaWeatherBuilder` 照 `AtmosphereData` 與 `ArenaWeather.asset` 建在 `Atmosphere` 底下（雷雲、雨、水環、落葉、地面霧、遠雷、空地月光、只照貓的補光、`BaseVolume`／`StormVolume`）；Build Intro 會跑，只改天氣跑 Tools > Arena > Build Weather。跟熔岩山頂共用的零件在 `StormBuilder`，不要各寫一份。
- 轉階段時場地邊緣的一圈紅色電光（`RimArcs`）留到戰鬥結束（Dec 23，使用者決定）：Timeline 的「Rim Sparks」Hold 在全亮，套用第二階段時由 `Boss/BossPhaseVisual` 的 `rim` 接手（強度 `rimLevel`），Boss 倒下時慢慢熄掉；純視覺，沒有判定。引用由 Build Transition 接上，單獨重建 Boss 後要再跑一次。
- 遠雷（`Core/StormLightning`）用 `SetHeld(來源, true)` 暫停：暴風還沒全開時由 ArenaAtmosphere 按住，Boss 出落雷、大迴旋時由 `Cutscene/ArenaStormCues` 按住（**背景閃電不能跟落雷預兆同時出現**）；有新的落雷類招式要加進 `ArenaWeatherBuilder.QuietMoves`。
- 濃霧會把 30 m 外的東西洗成一片灰，所以雲（`StormCloud.shader`）和遠處的閃電柱（`SkyBolt.shader`）不吃霧；天空中的新東西也要這樣做。
- `Atmosphere` 底下有好幾盞方向光（補光、閃光燈），Builder 找主光時要排除 `ArenaAtmosphere` 的子物件。
- 召喚石柱（`Hazards/RitualStones`，六根貓耳石柱，`SM_RitualStone_A..F`）：字與柱腳的光跟著魔法陣亮、第二階段一起變紅。北邊兩根由右往左讀「符滅之處　可避狂旋」，是大迴旋安全區的提示；字在 `SM_ArenaStorm.py` 的 `VERSES`。柱腳光的範圍不要拉大，會把場地裡的角色染色。
- 地板是一整片祭壇石板 `SM_RitualFloor`（高 3 cm 以內、沒有碰撞），地面類的模型都用 `M_Palette_Wet`。

## 美術改造 Phase 6 之後的規則（Nov 5，`docs/Art/ART_STYLE.md`「休息區」）

- 休息區的佈景由 `HubSceneryBuilder` 照 `HubLayoutData` 的「佈景」建在 `Level/Scenery` 底下（Build Hub 最後會跑；只改佈景跑 Tools > Hub > Build Scenery，原地重建並存檔，不動其他物件）。Hub 場景裡 HubBuilder 的物件被收進 `HubContent` 分組，Builder 在整個場景裡找 `Level`／`Stations`。
- 玩法物件照舊：HubBuilder 的地面方塊、樹幹碰撞、隱形牆、站點本體的碰撞、Interactable、站位點與站點鏡頭都在，只是佔位外觀的 Renderer 關掉；不要刪 `Level`／`Stations` 裡關掉外觀的物件。村長的模型見「村長的模型」。
- 佈景的碰撞（使用者要求：走得到的模型不能穿過去）：HubSceneryBuilder 在玩家走得到的模型加簡單的方塊或膠囊（Default 層，鏡頭也會被擋，同樹幹）——第一排樹的樹幹（照模型樹幹粗細，不比 `trunkRadius` 細）、村子小道具（木桶、井、指路牌、燈柱、燈籠柱是膠囊，其他是包住整個模型的方塊；半徑小於 `PostRadius` 的細柱放在 Ignore Raycast 層，只擋人不擋鏡頭，不然走過時鏡頭會被拉近約 0.35 秒）、鐵匠鋪的背牆、水槽、風箱（`StationBlockers`，數值跟著 `SM_Blacksmith.py`）與鐵砧、營火對面與側邊的座椅圓木。刀盾狗坐的 `SeatLog_Front`（站位點在正上方）、地基、門前平台、鋪石這類低矮的照舊走得上去；牆外的佈景走不到，不加碰撞。新增擺在可走範圍裡的佈景時一起加碰撞。競技場的暗林佈景仍然沒有碰撞（Phase 7 的規則不變）。
- 站點模型（`Art/Blender/assets/hub/`）照 HubBuilder 的碰撞尺寸做：改了站點的佔位尺寸或座椅圓木的位置，模型腳本要一起改（座椅頂面 0.44 m = 刀盾狗的坐姿高度）。小道具的位置在 `HubLayoutData.props`，不要擋到小路與站位點。
- 中央廣場（Dec 23）：`HubLayoutData.plazaPosts` 的燈柱兩兩拉繩掛燈籠（`BuildPlaza`，繩子是程序網格），鋪石貼地、沒有碰撞；井、指路牌、長椅、西側菜園、曬衣繩都在 `props`。**石板上與它周圍（中心半徑約 6 m 內）不放東西，站點之間的直線也要留空**（使用者決定：擺在廣場邊會覺得擠、擋路；引導光點與村長開場也是走直線），燈柱圍在外圈、燈籠掛高掛疏，村長開場對話與傳送門的站點鏡頭前面也不要擺東西；指路牌的牌子方位寫在 `SM_HubPlaza.py` 的 `SIGNS`，搬動它或站點時一起改。
- 傳送門的漩渦（Dec 23）：`SM_PortalVortex` 四層由 `DressPortal` 掛 `Spin`（轉速與紫光在 `HubAtmosphereData`），取代 HubBuilder 的旋轉圓盤（圓盤跟其他佔位外觀一樣只關 Renderer）。
- 地面與草（Dec 23）：小路、廣場、站點前的泥土範圍只由 `HubSceneryBuilder.DirtDistance` 決定，地面的色塊與草的分布都讀它，要改路形只改這裡。草是 `SM_HubGrass.py` 的七種（密度 `grassDensity`）；**村莊裡（隱形牆以內）只放矮的深綠色草、三葉草、蕨類與花，不放高草**（使用者決定：會像荒廢沒人打理），`SM_HubGrass_B`／`_C` 只給牆外；序章共用的 `SM_Grass_Clump` 只剩牆外在用。樹的模型不重做（使用者問過、評估後維持）。
- 後院的雞（Dec 23）：`Hub/ChickenFlock` 是純視覺（沒有碰撞、不避障），`chickenHome`／`chickenRoam` 的圈裡不要擺東西；它是 IPlayerBinding，所以 Build Scenery 結尾會重跑 `PlayerSpawnerBuilder.Wire`；標題畫面的複本沒有玩家，雞照樣散步。小屋東西兩側各留一條走道通後院，擺東西時不要堵住。
- 天空是 `Sky_HubDusk`（漸層，顏色在 `HubAtmosphereData`，Tools > Hub > Apply Atmosphere 寫回材質），場景有 `BaseVolume`（`VP_LowPolyBase`）。營火火焰片的閃爍幅度與速度在 `HubAtmosphereData`。

## 標題畫面與存檔欄位（T31–T33，Nov 20）

- 存檔欄位（T31）：規則見上方「第二個 static 例外」。新遊戲 = `ProfileStore.StartNewProfile(slot)`（清空並立刻寫檔，所以剛開的新遊戲也會占一格）；載入 = `SelectSlot(slot)`；之後所有讀寫都是目前這一格。ESC 選單的「重置存檔」只清目前這一格。
- 標題畫面（T32）：`Title.unity` 由 TitleBuilder（Tools > Title > Build Title）整個重建：附加開啟 Hub 場景（不存檔），複製主光（HubAtmosphere）、`BaseVolume`、Main Camera（拿掉 CinemachineBrain）、正式佈景 `Level/Scenery`、營火的火光；佈景只留跟標題鏡頭視野相交的件（`TitleLayoutData.cullMargin`、`cullDistance`），所有碰撞拿掉；不放村長與站點的玩法物件（使用者決定：村長會被選單擋到）。刀盾狗是角色 prefab 的複本、拆到只剩外觀與 DaoDunDogAnimator，放在營火站位點，TitleBackdrop 讓它坐好。鏡頭 = 營火站點鏡頭再照 `TitleLayoutData` 位移、轉向（狗和火在畫面右側）。小屋窗戶的發光跟遊戲名同色，標題畫面把 `TitleLayoutData.dimmedGlowModels`（`SM_Hut`）的 `M_Palette_Emissive` 換成調暗的複本 `Models/Title/Materials/M_Palette_Emissive_TitleDim.mat`（每次 Build Title 照原材質乘 `dimmedGlowTint`、`dimmedGlowEmission` 重做；Dec 4 使用者決定），休息區的窗戶照舊發光。Build Hub 與 Tools > Hub > Build Scenery 結束時會自動重建標題畫面（已存在時），所以休息區美術改了標題背景會跟著變。
- 標題介面（T32、T33，`UI/TitleMenuUI`，文字與版面在 `TitleUIData`，顏色沿用 HubUIData、返回提示沿用 PauseMenuData）：左上遊戲名「刀盾狗大冒險」（暫定）、左下開始遊戲／設定／退出遊戲。開始遊戲 → 左側存檔欄位面板（四格：存檔 N、角色｜進度｜最後存檔時間，或「空存檔」）：點一格選取，下方出現「載入」「刪除」；空欄位「載入」變「新遊戲」、「刪除」不能按；在已選的欄位上再點一下（或再按確認）直接載入／開新遊戲；刪除先確認。返回讀 UI/Cancel。
- 設定沿用 ESC 選單：PauseMenuBuilder 在只有 TitleManager 的場景建標題版 PauseMenuUI（`settingsOnly`：不接 GamePause、Esc 不開、`OpenSettings` 直接開設定頁、在設定頁返回就關掉並送 `OnClosed`、不顯示重置存檔）。秘技照常能解開開發者模式開關，但標題畫面沒有 BattleManager／HubManager，不記進 BattleSession。
- 進場（T33）：`SceneFlow.EnterProfile(newGame)`：新遊戲進序章（不看「略過序章」，跟重置存檔一樣）；載入時序章完成或開發者模式勾了「略過序章」就進休息區營火旁（`startArrival`，黑幕淡入），否則進序章。開發者模式每次開或關都把「略過序章」清成關（`GameOptions.SetDeveloperMode`；Dec 11 使用者決定：打開開發者模式時不預設略過，要再自己勾），開發者模式關著時讀到殘留的「略過序章」也在 Awake 清掉。每個場景的 ESC 主選單都有「返回標題畫面」（先確認，`SceneFlow.ReturnToTitle`）。
- 背景驗收（T31–T33）：存檔資料夾用 Unity 讀（`script eval` 的 `Directory.GetFiles(Application.persistentDataPath)`）；Git Bash 看到的 LocalLow 可能是沙箱的舊快照。測前把 `save_editor_slot*.json` 複製到別處、測完刪掉測試欄位再還原，PlayerPrefs `BossFight.Profile.LastSlot` 設回原值；**每次離開 Play 都會寫回目前欄位**（`lastSaved` 會變）。按鈕用 `onClick.Invoke`、ESC 選單用反射呼叫 `Open`／`Confirm`／`Back`。

## 傳送門的大樹守衛重複挑戰（T34，Nov 20）

- 使用者決定的規格：傳送門清單多一列「大樹守衛」，底色血紅；完成第一個任務（「轉暈那隻小笨貓！」）才解鎖，之前不能選、中央金色鎖加四條金色鎖鏈拉到四個角；完成後第一次打開傳送門清單，鎖與鎖鏈先震動再碎裂、碎片掉出畫面，之後可以選。挑戰沿用序章從守衛登場開始的演出再開戰。勝利：播序章的勝利演出 → 勝利畫面「再挑戰」「返回休息區」；倒下：不播擊倒演出，直接 OIIA 的戰敗畫面（重試、返回休息區）；重試時登場第二次起可以長按跳過；ESC 主選單在重複挑戰時多「重新挑戰」「返回休息區」。
- 資料都在 `BossDefinition`（`TreeGuardian.asset`）：`showInPortal`、`unlockQuest`（SpinTheCat）、`portalRowColor`（alpha 0 = 一般按鈕色）、`portalArrival`（`GuardianChallenge`）、`portalDescription`。`IsPortalUnlocked`、`PortalUnlockPending` 由存檔算；`Portal.Opened` 發現要播解鎖演出時就 `ProfileStore.MarkPortalUnlockSeen`（中途關掉也只播一次），`Depart` 把 `portalArrival` 交給 `SceneFlow.GoToBattle(scene, arrival)`。
- 介面：HubStationUI 依列底色、上鎖（不能選，`interactable` 關）、播完演出才可以選並選到；鎖是樣板列上的 `UI/PortalLockUI`（HubUIBuilder 建，圖 `Models/UI/Ui_Padlock`／`Ui_ChainLink`／`Ui_Shard` 只在不存在時產生）。時間、震動、碎片數量與物理在 `HubUIData` 的「傳送門解鎖（T34）」。鎖蓋在列名稱上（使用者要鎖在選項中央）。
- 序章認出重複挑戰：`PrologueOutcome.IsChallenge` = 換場景進來的出生點是 `definition.portalArrival`（`ProfileStore.PeekArrival`，第一次讀到時判斷；別的元件在 Awake 讀也可以）。這時 `PrologueCutsceneFlow` 不播開場、`tutorial.Abort()`、直接播 `GuardianEntrance`，播完照原本的 `StartGuardianBattle`；跳過時補上登場結尾的天色與守衛（`ApplyEntranceEnd`，F1 略過登場也用）。開發者模式勾了「略過序章」時，序章的 SceneFlow 會在 GameOptions.Start 送設定時把人送回休息區；重複挑戰由 PrologueOutcome 在 Awake 呼叫 `SceneFlow.SuspendPrologueSkip()` 關掉（「略過序章」只管序章劇情）。結局不呼叫 `TryCompletePrologue`：勝利只 `ProgressRecorder.RecordBossDefeat`（傳送門清單顯示「已擊敗」，序章結果與序章獎勵不動）。重試與返回休息區都經 SceneFlow（`PrologueOutcome.Retry` 用同一個出生點重新進序章、`ReturnToHub` 回傳送門前）；F5 在重複挑戰時也走 `Retry`。
- 序章的演出 T34 起也能長按跳過（`CutsceneDirector` 的 manualClock 也累積長按，externalControl 跳過算正常結束、送 `OnCutsceneFinished(true)`）；目前只有重複挑戰的登場會傳 canSkip。登場的 CutsceneDirector 接 `IntroCutsceneSettings`（只用 skipHoldTime），跳過提示是 `ChallengeSkipPrompt` Canvas，出生點是 `Spawns/GuardianChallenge`（教學對話的站位，面向菊花與守衛）；這三樣由 GuardianChallengeBuilder 建，Build Cutscenes 結尾會跑。
- ESC 選單：PauseMenuBuilder 在有 PrologueOutcome 的場景建 6 顆（多重新挑戰、返回休息區），PauseMenuUI 不是重複挑戰時藏起這兩顆、視窗縮回原本 4 顆的高度。序章的戰敗畫面不推薦簡單模式（`GuardianVictoryUI.defeatHint` 留空：序章選單沒有難度頁）。
- 背景驗收（T34）：用沒用到的欄位 4 測（`script eval` 把測試存檔寫進 `persistentDataPath/save_editor_slot4.json`、LastSlot 設 3；Git Bash 看到的 LocalLow 是沙箱快照，寫進去 Unity 讀不到），測完刪掉、LastSlot 設回原值。打開傳送門用反射呼叫 `HubManager.Open`，解鎖用 `ProfileStore.CompleteQuest`；演出畫面用 `Application.onBeforeRender` 定時 `ScreenCapture.CaptureScreenshot`（Pipeline 的 screenshot 只拍相機、沒有 Overlay UI）。出發用 `SceneFlow.GoToBattle("Prologue", "GuardianChallenge")` 或面板按鈕的 onClick；跳過用反射呼叫 CutsceneDirector 的 `Skip`；勝利用 `IBattleDebugTarget.DebugDefeatBoss`。Unity 的 Temp 資料夾離開 Play 時可能被清掉，測試腳本放 Temp 以外。

## 打擊感：被打退與招式踏步（Nov 21，使用者決定）

- 玩家被打退由被打方結算（PlayerController 訂閱 `PlayerHealth.OnDamageTaken`），所有攻擊來源（OIIA 貓、大樹守衛、小樹精、菊花）都適用：方向是遠離 `DamageInfo.sourcePosition`（Hazard 的來源是 Boss 本體），只算水平，曲線先快後慢；撞牆、樹由 CharacterController 擋住。距離與時間在 PlayerStats 的「被打退」：空中受擊 2.5 m＞受擊（含破防）1.2 m＞格擋 0.6 m＞盾反 0.25 m（盾反停頓結束後才推）。攻擊自己帶 `DamageInfo.pushDistance`（菊花）時，地上受擊改用攻擊的值。
- 地上被直接打中：推開的 `hitKnockbackTime` 內不能移動（`IsHitStunned`，動作照常可按）。格擋、盾反推開時照常操作。
- 空中被直接打中：`PlayerAction.Launched`（排在 enum 最後）。轉向攻擊來源、往後飛、往上彈 `airHitKnockbackLift`，DaoDunDogAnimator 沿打退方向轉一圈（後空翻）；`airHitKnockbackTime` 到而且落地才結束，期間不能操作。擊飛不另外給無敵（使用者決定沿用受擊無敵 0.5 秒）。Teleport 會結束擊飛。
- 貓掌連拍／三連拍：每拍一下，Boss 沿鎖定的攻擊方向往前踏 `PawSwipeData.lungeDistance`（0.6 m／0.12 秒）。踏到離玩家身體 `lungeStopGap` 就停，不出場地；地上下一下的範圍跟著移動。強化的最後一下用 `finisherLungeDistance`（預設 0，二階段帶電那下站定）。其他招式要踏步時照這個做法，數值放在招式的 BossMoveData。
- F12「刀盾狗」頁與貓掌連拍的招式頁都能調這些值。

## 狂戰貓 Boss 戰（T35 起，Nov 21，`docs/boss-berserker-cat.md`）

- 企劃書的「已確認事項」是使用者確認過的決定（單位 1 身位 = 0.9 m、基準傷害 12、血量 2400、狂戰貓用企劃書自己的失衡規則、只有上斬開放畫面停頓、霸體刪除、墜月 25% 鎖血並從第二階段重試、鈴鐺 3D 音效、命名）；實作照那一份，數值換算成公尺寫進 SO。
- 場景（T35，使用者決定：場地先沿用序章，之後再換；Dec 3 換成熔岩山頂，見下方「熔岩山頂場景」）：`BerserkerCatArenaBuilder`（Tools > Berserker Cat > Build Arena）每次都把 `Prologue.unity` 整份複製過來（已存在時覆寫內容、保留 .meta），再拿掉序章專屬的物件（教學、菊花、小樹精、守衛戰鬥與 UI、序章演出、Debug 工具、菊花的土包、重複挑戰出生點），連序章的輸入鎖仲裁（`Prologue` 物件）也拿掉（T36 起由 BattleManager 自己上鎖，跟 BossArena 一樣），接著跑 `BerserkerCatBuilder.BuildInScene`（T36），最後 `BerserkerCatSceneryBuilder.Build` 把序章的佈景換成熔岩山頂。序章的鏡頭、主光、出生點這類共用物件改了要重跑 Build Arena；之後各任務在這個場景加的物件也要由 Builder 建，加在 `BuildInScene` 裡（Build Arena 結尾會跑）。開始前目前的場景要先存檔（不跳對話框）。
- 玩法的場地半徑照舊是 `Arena.asset` 的 16.2 m（Boss、墜月的刀月與取樣）；Dec 3 起四周沒有隱形牆，山頂邊緣約 16.8–18 m，外面是懸崖。玩家從南側 (0, −15) 的 `Spawns/Start` 出生。
- 入口：`Progression/Bosses/BerserkerCat.asset`（id `berserker_cat`）；`BossDefinition.developerOnly`（T35）的 Boss 只在開發者模式開著時列進傳送門清單（Portal 接 GameOptions，HubBuilder 會接；只重接傳送門用 Tools > Hub > Wire Portal），沒有 Debug 程式的正式 build 一律不列。T46 起首通獎勵技能點 ×3。
  Dec 4 起（使用者決定）：傳送門清單的順序是 OIIA 貓 → 狂戰貓 → 大樹守衛（GameDatabase.bosses 的順序；Build Arena 新建定義時插在 OIIA 貓後面），狂戰貓不再是 developerOnly，一開始是灰色、不能選，擊敗 OIIA 貓後就能選。解鎖條件是 `BossDefinition.unlockBoss`（擊敗過那隻 Boss，跟 `unlockQuest` 都設時兩個都要達成）；`portalLockChains` 關掉的列上鎖時只是變灰（底色乘 `HubUIData.lockedRowTint`、名稱 `lockedRowTextColor`），沒有鎖與鎖鏈、解鎖時也不播碎裂演出（大樹守衛照 T34 有鎖鏈）。開發者模式不會跳過這個鎖。清單固定三列，傳送門面板 T34 的 560 高放不下說明，HubUIBuilder 改成 760×640。
- 背景驗收（T35）：開發者模式用 `GameOptions.SetDeveloperMode` 切換後呼叫 `Portal.Opened(null)` 看 `entries`；出發是 `Portal.Depart(BerserkerCat.asset)`；牆用從中心往 8 個方向的射線（約 16.2 m 打到 `Wall_*`）；移動是 `InputSystem.QueueStateEvent` 按住 W；ESC 選單用反射呼叫 PauseMenuUI 的 `Open`、`titleButton.onClick`、`Confirm`。測前備份存檔資料夾的 `save*.json`，測完還原。
- 佔位模型與戰鬥流程（T36，選項是計畫確認過的預設）：
  - `Editor/BerserkerCatBuilder`（Tools > Berserker Cat > Build Boss；目前不是狂戰貓場景時先存好再打開它）建 `Assets/Prefabs/BerserkerCat.prefab`（每次覆寫；外觀見「狂戰貓的模型」）。元件照 OIIA：實心碰撞、Hurtbox、BossHealth、BossController（還沒有招式，Boss 只會轉向玩家）、BossStagger、ExecutionTarget、LockOnTarget、BossTelegraphFlash、BossHitFeedback、BossDamageFeedback、BossStunVisual（不放星星）。BossImpactFeedback 等有招式（T39）再接。
  - 場景裡另建 BattleManager（沒有登場與轉階段演出 → 直接開打），接著跑 DebugToolsBuilder.Wire 與 `BattleUIBuilder.Build(BerserkerCatBuilder.BattleSettingsPath, BattleUIDataPath)`（BossArena 版 ESC 選單：繼續、設定、難度、重新挑戰、返回休息區、返回標題、退出）。`BattleUIBuilder.Build()`（選單）在狂戰貓場景自動用狂戰貓的兩份資產。
  - 資產（只在不存在時建立）：`ScriptableObjects/Boss/BerserkerCat/` 的 `Stats`（血量 2400、失衡 3 秒後每秒 −10、頭暈受傷 ×2、轉身 360 度/秒先照 OIIA）、`Phases/Phase1`（2400、失衡上限 100、喘息 1.0–1.5 秒）、`Phases/Phase2`（1200、失衡上限 130、喘息 0.5–1.0 秒；轉階段演出是 T43，在那之前 `transitionTime` 2 秒的佔位：無敵、自動換階段）、`BerserkerCat`（BerserkerCatData：碰撞大小與鎖定構圖，看胸口 1.7 m、標記 1.95 m、半徑 1.8 m、俯角 15°）、`Arena`（複製大樹守衛的 ArenaData，半徑 16.2 m）；`Battle/BerserkerCatBattle.asset`（勝敗節奏複製 OIIA、boss = berserker_cat）、`UI/BerserkerCatBattleUI.asset`（複製 OIIA 的，名稱「狂戰貓」、刻度 50% 與 25%）。第二階段的衰減 −15 等企劃書的失衡規則見下方 T42。
  - 姿勢：`Boss/BerserkerCatPoser`（程序化，手臂與雙腿是兩段式 IK，刀是 Model 的子物件、照姿勢擺握點與刀身方向）。架式 enum `Boss/BerserkerCatStance`（無、左上、右後、上、丟出、落地、回整，T37 起選招共用；往後加）、動作 `BerserkerCatAction`（踱步、理毛、暈眩跪地）、尾巴 `BerserkerCatTail`（低垂慢擺、豎直炸毛）；飛機耳 `SetEarsFlat`、紅眼閃 `FlashEyes`、搖臀 `SetHipWiggle`。每個架式的姿勢（`BerserkerCatPose`）是 Poser 上的視覺參數，重建 prefab 會蓋回程式裡的預設值。丟出架式把手上的刀藏起來（T40 換成場上的刀）。踱步只有原地步伐，繞著玩家走是 T37 的 AI。
  - `Boss/IBossReactionPoser`（Flinch、Fall、ResetPose、SetStunned）：BossDamageFeedback、BossStunVisual 的 `poser` 改成接任何實作它的元件（OiiaCatPoser 也實作，SetStunned = 搖晃）。狂戰貓頭暈時 SetStunned 單膝跪地插刀，結束回到原本的架式（回整是 T42）。
  - 挑戰次數依 Boss id（`BattleSession.BeginChallengeAttempt(BattleSettings.boss.id)`；全域的 `BattleSession.Attempt` 已刪），OIIA 貓與狂戰貓分開算；「看過轉階段」T43 起也依 Boss id（`BattleSession.IsTransitionSeen(id)`／`MarkTransitionSeen(id)`），「看過開場」T45 起也依 Boss id（`BattleSession.IsIntroSeen(id)`／`MarkIntroSeen(id)`；F5 的訊息讀 `BattleManager.IntroSeen`）。BattleManager 給 Debug 面板的 Boss 名稱讀 `BattleSettings.boss.displayName`。
  - Debug：`Debug/BerserkerCatDebugTools`（DebugToolsBuilder 在 Boss 有 BerserkerCatPoser 時加上）F8 下一個架式、F9 肢體提示（無 → 尾巴豎直炸毛 → 飛機耳 → 紅眼閃 → 搖臀）、F10 動作（站著 → 踱步 → 理毛 → 暈眩跪地），左邊玩家狀態下面一行顯示目前的值；只改姿勢，不動狀態機。
  - 背景驗收（T36）：截圖用 `script eval` 建一台停用的 Camera，`targetTexture` + `Render()` 寫 PNG 到專案外（`capture_game_view --save_path` 只能存專案裡，會存進 `Assets/Temp`，截完要刪）；架式用 `BerserkerCatPoser.SetStance`；鎖定用反射呼叫 `PlayerController.SetLockTarget`；失衡用 `BossStagger.AddImbalance`；F1／F6／F7 用反射呼叫 BossDebugTools 的 `NextPhase`／`DefeatBoss`／`KillPlayer`；受擊用 `BossHealth.TakeDamage(new DamageInfo(…))`；ESC 選單用反射呼叫 PauseMenuUI 的 `Open` 再 `hubButton`、`confirmYesButton` 的 onClick。測前備份 `save*.json`，測完還原。
- 架式選招（T37，選項是計畫確認過的預設）：
  - `Boss/IBossMoveSelector`：接在 BossController 的 `moveSelector` 欄位時，F3 指定以外的選招、走位、喘息都交給它（`MoveChoiceSource.Stance`），一招結束後 Idle 為 0 秒；沒接時照舊（OIIA 貓、大樹守衛不受影響）。
  - `Boss/BerserkerCatMoveSelector`（Boss 根物件）讀 `BerserkerCatStanceData`（`Boss/BerserkerCat/Stances.asset`，只在不存在時建立）：每次進入架式依「架式 × 距離分級」加權抽一個候選——出招（正常結束後進入招式的 `endStance`）、收刀／不派生（`Hold`：等到維持上限再做那個架式的超時處理：收刀 0.6 秒 → 無、落地拔刀 1.0 秒 → 右後、丟出取刀）、踱步、逼近、四足衝刺逼近、緩步逼近（左上的遠距離，超時收刀）、取刀（玩家離刀插點 2.7 m 內拔刃斬、以外瞬刃劍氣）。權重表是企劃書第一階段的起始權重；「突進斜砍」「斜砍（快速版）」都指向同一招斜砍。
  - 距離分級從狂戰貓的身體表面（`BossController.BodyRadius`）量到玩家中心（使用者決定）：近 < 1.8 m、中 < 4.5 m，等於中心距離 < 2.55 m／5.25 m。
  - 連段：從「無」出第一招開始、回到「無」結束，接著喘息（踱步，`BossPhaseData.moveIntervalMin／Max`：第一階段 1.0–1.5、第二階段 0.5–1.0）。攻擊招數（`countsTowardCombo`，架刀、怒吼不算）達上限（第一階段 4、第二階段 6）後必定收刀：在落地先拔刀，在丟出照常取刀且不計入。同招最多連續 2 次；擲刃每次連段一次；丟出中做完一個空手動作必定取刀。「收刀／不派生」的權重從連段第 2 招起每招 +10（使用者決定），只加在表上本來有收刀／拔刀的格子。
  - 暈眩打斷時連段歸零、架式換成回整，暈眩結束必定怒吼 → 無（使用者決定 T37 就接上；真的怒吼是 T42）；轉階段時連段歸零、回到無。
  - 假招式（`Boss/Moves/BerserkerCatPlaceholderMove`，資料 `Boss/BerserkerCat/Moves/Phase1/` 12 份，只在不存在時建立）：只有預兆、出招、後搖與起訖架式，傷害 0、沒有判定。不可格擋的招壓飛機耳、閃紅眼，上斬、水平斬豎尾巴，飛撲壓制搖臀；擲刃在出手時記下刀插點（朝玩家最遠 7.2 m），拔刃斬在預兆時衝過去、瞬刃劍氣瞬移過去。T39 起換成真招式（繼承 `BerserkerCatMove`、資料繼承 `BerserkerCatMoveData`）。
  - BerserkerCatBuilder 建選擇器與假招式，並檢查權重表（每個候選招式的啟動架式都包含它所在的架式，取刀技從丟出啟動）。
  - 延後：上斬被格擋後跳斬 +20、補血時斜砍 +20、命中擊飛改理毛（要真的命中結果，T39／T42）；第二階段新招、右後與落地的收刀／拔刀權重減半、維持上限 ×0.7（T43）。
  - Debug：BerserkerCatDebugTools 在姿勢那一行下面顯示架式與維持時間、動作、連段數、距離分級、刀插點、上一個選擇、候選與實際權重（含 +10 與排除原因）、最近的架式轉換；Console 每次轉換寫一行（`右後 —上斬→ 上（連段 2/4）`）。F8–F10 照舊只改姿勢，開打後下一次換架式就蓋掉。右上 Boss 面板的招式清單在有選擇器時不標綠。F12「Boss」頁多一區「架式（狂戰貓）」：維持上限、收刀與拔刀時間、連段上限、同招上限、收刀遞增、距離分界、取刀分界、走位速度。平衡面板的欄位可以是 int（四捨五入），複本替換也會往下找 `[Serializable]` 類別的欄位與陣列（架式表的候選指向招式資料，不然複本對不上）。
  - 背景驗收（T37）：`EditorApplication.update` 掛驅動，每 7 秒用 `PlayerController.Teleport` 把玩家擺到近／中／遠、設 `ForcedInvulnerable`；訂閱 `BerserkerCatMoveSelector.OnStanceChanged` 記錄轉換（`AppDomain.SetData` 跨 eval 保存），再逐條比對企劃書的轉換表；暈眩用 `BossStagger.AddImbalance`，第二階段用 BossDebugTools 的 `NextPhase` 再打一下。
- 玩家受擊反應（T38，選項是計畫確認過的預設與使用者的決定）：
  - 攻擊用 `DamageInfo.reaction`（`Core/HitReaction`，往後加）指定等級：小、中、大、極大、地面擊飛、壓制；`Default` 照原本的「被打退」規則，OIIA 貓、大樹守衛、小樹精、菊花都沒改，所以完全照舊。`DamageInfo.blockPushDistance` 讓招式覆寫格擋的推開距離（0 = 不覆寫；例如狂嵐旋斬每圈「格擋時只推小」）。盾反一律照原本的 0.25 m。
  - 結算在被打方（PlayerController 訂閱 `PlayerHealth.OnDamageTaken`），數值在 PlayerStats「受擊反應」，F12「刀盾狗」頁都能調：
    - 小：推開 0.45 m／0.15 秒，期間只鎖移動，動作照常（跟原本的地上受擊一樣）。
    - 中：推開 1.35 m、硬直 0.4 秒（`PlayerAction.Staggered`：不能移動、出動作、舉盾；揮刀、蓄力、啃骨頭中斷）。
    - 大：仰躺著被推開 2.7 m（0.45 秒），停下後再躺 `knockdownLieTime` 0.2 秒，然後起身 0.8 秒（`PlayerAction.KnockedDown`）。
    - 極大：被擋下時後滑 3.6 m／0.5 秒（期間不能移動，動作照常）；沒擋下或破防時擊飛：彈到 2.8 m 高、水平 3.6 m，飛行時間由高度與重力算（約 0.95 秒），沿用 `PlayerAction.Launched` 的後空翻，落地接倒地。
    - 地面擊飛：彈到 1.4 m 高、水平 2.7 m（約 0.67 秒），落地接倒地。
    - 壓制：反應是壓制的攻擊直接命中就 `PlayerAction.Pinned`（仰躺、不推開、不能操作）；之後的壓制攻擊（連抓）延長壓制，換成別的等級的攻擊（踢開用大）就照那個等級放開。被壓住時受擊後無敵不擋攻擊（使用者決定：連抓間隔比 0.5 秒短），F2 強制無敵照樣全閃，沒有掙脫。攻擊方被打斷時用 `Hurtbox.Pinnable`（`Core/IPinnable`，PlayerHealth 實作）的 `ReleasePin` 放人；`pinMaxTime` 3 秒沒再被打也會自己起身（保險）。
  - 使用者決定：倒地與起身不另外無敵（只有受擊後的 0.5 秒；Dec 18 起倒地到起身開始後 0.5 秒無敵，見「試玩回饋 4」），也不能翻滾提早起身；在空中被小、中、沒指定的攻擊打到照原本的空中擊飛（2.5 m），大以上照等級（空中被大打到也倒地，落地後才開始躺著的計時）。
  - 倒地中被小、中、沒指定的攻擊打到只推開，繼續躺著或起身；大、擊飛、壓制會重新開始。破防時：小、中照原本的破防 1 秒（距離用那個等級的），大以上當成沒擋下。
  - 姿勢（DaoDunDogAnimator「倒地與壓制」）：硬直整段後仰；倒地與壓制往後仰躺（`knockdownFallTime` 0.2 秒倒下，起身照 `PlayerController.LyingWeight`）。
  - 測試：狂戰貓的 BerserkerCatDebugTools（現在也是 IPlayerBinding，PlayerSpawnerBuilder.Wire 會接）F11 從狂戰貓的位置對玩家打一下目前選的等級（12 傷害、可格擋可盾反；壓制不可格擋，接著打 3 下連抓再用大踢開，傷害照企劃書 0.4／0.4 × 3／0.6 倍），Shift+F11 換等級；面板顯示上一次的結果、推開距離、最高高度與恢復時間（`LastDistance` 等屬性，背景驗收讀）。測試參數是 Debug 元件的欄位，不在正式流程裡。
  - 背景驗收（T38）：`EditorApplication.update` 驅動，先把 BossController 關掉、Boss 擺回場中心（Boss 走到場邊時把玩家瞬移過去會被牆外的樹擋住，距離變短），玩家 `Teleport` 到 Boss 南方 6 m；格擋、盾反用反射把 `IsBlocking` 設 true、`blockStartTime` 設成 1 秒前／現在，受擊後無敵用反射清掉；空中用 Teleport 到 1.2 m 高；直接呼叫 `BerserkerCatDebugTools.FireTest`。回歸是對 PlayerHealth 直接 `TakeDamage`（沒指定等級）量距離；序章要先把 PlayerPrefs `BossFight.Options.SkipPrologue` 設 0（不然會被送回休息區），出生點在南牆邊，往北推才不會撞牆，測完設回原值。
- 持刀招式（T39，選項是計畫確認過的預設）：
  - 架刀、斜砍（快速版、突進版）、反手斬、上斬、水平斬換成真招式；跳斬、擲刃、空手招、取刀技、怒吼仍是 T37 的假招式（T40–T42）。BerserkerCatBuilder 第一次跑時把 `Moves/Phase1/` 這五份假招式資產換成真的類別（改 .asset 裡的腳本 GUID，資產 GUID 不變、架式表的引用不斷），並在那時寫入預設值；之後照「只在不存在時建立」。換過類別後要把記憶體裡的 `Stances.asset` 卸載重讀（Builder 會做），不然候選讀起來是 null。
  - 傷害 = `BerserkerCatData.baseDamage`（12）× 招式的 `damageMultiplier`；`BossMoveData.damage` 不用（0）。每招的「被格擋失衡值」`blockImbalance` 先寫進資料，企劃書的失衡規則（格擋加值、盾反 × 1.75、懲罰窗口加值、丟出 × 1.2）是 T42，在那之前照現有規則（盾反 +25）。
  - 一刀（BerserkerCatSwordMove）：預兆擺蓄力姿勢、轉向玩家，地上以 Boss 為圓心的扇形（張角 360 時是圓，`GroundTelegraph.MoveSector` 跟著轉）由中心往外填，預兆結束鎖定方向；出招 `Poser.Swing` 揮刀、開判定 `swingTime` 秒（`Hitbox.SetSector`：圓柱判定加上張角，看到的扇形就是打得到的範圍），同時往前踏（踏到玩家身前就停、不出場地，地上範圍畫在預計的落點），放刀光並送 Impact。受擊反應等級照資料（T38）。
  - 數值（企劃書沒寫的範圍與位移是計畫的預設）：斜砍 預兆 0.5（無架式：抬手＋停頓）／0.25（左上快速版：只有刀刃反光）、揮刀 0.2、扇形 3.6 m 120°、小、往前 0.45 m，預兆開始時玩家不在近距離就是突進版 1.8 m；反手斬 0.25／0.15、3.3 m 120°、小；上斬 0.3（重踏塵土、刀尖刮地火花、尾巴炸毛）／0.12、3.8 m 60°、極大；水平斬 0.5（後伸、扭身、刮地火花、尾巴炸毛）／0.15 轉一圈、圓 2.7 m、大，後搖踉蹌 0.8；架刀 抬刀 0.45 → 維持 0.3–1.5 秒（刀身微光、不在近距離時緩步逼近）→ 放刀前 0.15 秒反光。F12 的招式頁都能調（受擊反應等級用數字：1 小、2 中、3 大、4 極大）。
  - 架刀不送預兆閃光與預兆音效（`BossMove.SendsTelegraph` = false，OIIA 與守衛照舊）：沒有傷害，提示只有刀身微光與反光，之後的快速斜砍有自己的白光預兆。
  - 畫面停頓只開放上斬（已確認事項）：`DamageInfo.hitStop`（`Core/HitStopSpec`）由被打方的 PlayerHealth 用自己的 HitStop 播，被擋下 0.10 秒、命中擊飛（直接命中或破防）0.15 秒接 0.3 秒 0.3 倍速慢動作；盾反照舊只有玩家自己的 0.1 秒。上斬被擋下時另外送 `BerserkerUpswingClash`（中度震動）。其他招不加停頓。上斬的鏡頭（格擋略拉遠、擊飛跟著上升）與鈴鐺音效延到 T45、T40（使用者決定；T45 已做，見下方 T45）。
  - 打擊回饋：Boss 根物件加 BossImpactFeedback＋FeedbackEmitter＋CinemachineImpulseSource（`CombatFeedbackBuilder.SetupBossFeedback`／`WireBossAudio`）；`BossImpactKind` 往後加 BerserkerSlash、BerserkerUpswing、BerserkerUpswingClash、BerserkerSpin、BerserkerScrape、BerserkerGlint，`CombatFeedbackData` 同名欄位，佔位音由 BerserkerCatAudioBuilder 合成（`Audio/Placeholder/BerserkerCat`）。刀光先用 `Fx_DogSlashHeavy`、`Fx_ImpactRing` 放大染色；塵土與火花是 `Fx_BerserkerDust`、`Fx_BerserkerSparks`（Dec 25）。
  - 揮刀動作在 BerserkerCatPoser：`movePoses`（`BerserkerCatMovePose` 往後加）、`SetMovePose`（平滑過去，蓄力）、`Swing(to, 秒, via)`（照時間掃過去，via 控制刀走的弧線）、`Spin`（整隻轉圈）、`ClearMovePose`；刀身 `SetBladeGlow`／`GlintBlade`（Builder 接 `blade` 的 Renderer）、刀尖 `SwordTip`。重建 prefab 會蓋回程式裡的姿勢預設值。
  - 派生（選擇器從 `BossController.OnMoveHit` 拿這一招的結果）：被格擋或盾反 → 下一次抽選時 `bonusMoveIfBlocked` 權重 +`bonusWeightIfBlocked`（上斬 → 跳斬 +20）；`tauntIfLaunched` 的招（上斬，T40 的拔刃斬照用）命中擊飛 → 不接攻擊，`Stances.tauntChance`（50%）理毛嘲諷 `tauntTime` 1.5 秒後回到無（連段結束、接喘息），否則立刻收刀。玩家在近距離補血 → `healPunishMove`（斜砍）權重 +`healPunishBonus` 20；補血狀態由 BattleManager 訂閱 `PlayerController.OnActionChanged` 轉成 `BossController.TargetHealing`（Boss 不引用玩家）。
  - 背景驗收（T39）：`EditorApplication.update` 驅動，F3 指定招式時用反射把選擇器的 `data` 設成 null（Boss 不自己抽選、只出指定的招），每招前 `Teleport` 玩家到 Boss 南方 2.2 m（突進版 4.5 m，這時保留架式表）、補滿血、清受擊後無敵；格擋與盾反是在 PlayerLoop 的 PreLateUpdate 開頭插一段（玩家 Update 之後、Hitbox LateUpdate 之前）用反射把 IsBlocking 設 true、blockStartTime 設成 1 秒前／0.02 秒前（`InputSystem.QueueStateEvent` 的虛擬手把在背景時常常送不進 Block 動作）；停頓用每幀的 `Time.timeScale`（真實時間）量，命中結果訂閱 `OnMoveHit`、衝擊訂閱 `OnMoveImpact`。自然打鬥是玩家 `ForcedInvulnerable`、每 6 秒換近／中／遠，訂閱 `OnMoveChosen` 與 `OnStanceChanged` 整理每次連段。測前備份 `save*.json`，測完還原。
- 跳斬、擲刃、取刀技（T40，選項是計畫確認過的預設與使用者確認的五個問題）：
  - 跳斬、擲刃、拔刃斬、瞬刃劍氣換成真招式（BerserkerCatBuilder 照 T39 的做法把 `Moves/Phase1/` 這四份假招式資產換成真類別、資產 GUID 不變，換的時候寫入預設值）；還是假招式的只剩貓爪連擊、飛撲壓制（T41）與怒吼（T42）。傷害照 T39：基準 12 × 倍率（跳斬 24、擲刃 14.4、拔刃斬 18、瞬刃劍氣 15.6），失衡值寫進資料（跳斬不累積），規則是 T42。
  - 跳斬：預兆 1.1 秒（起跳 0.3 → 停頓 0.6 → 劈砍 0.2）。紅：飛機耳、紅眼閃、哈氣聲（`BerserkerHiss`，跟原本的紅光預兆聲疊在一起，使用者確認）。起跳到 6.2 m，空中關掉本體碰撞。紅色落點圈（2.25 m）前 `trackTime` 0.6 秒跟著玩家、之後鎖住，整段由圈心往外填滿，填滿 = 落地 = 判定；Boss 落在圈心前 `landOffset` 1.6 m，刀砍在圈心（使用者確認）。簡單模式多的預兆加在鎖定段。反應大；落地強烈震動（`BerserkerJumpLand`）、裂痕 5 秒、煙塵 1.5 秒。結束架式落地，之後照 T37 拔刀 → 右後。起跳時鏡頭上仰延到 T45（已做，見下方 T45）。
  - 擲刃：預兆 0.7 秒，後仰（`ThrowWindup`）、刀刃反光、鈴鐺急響；地上一條白色飛行路線（寬 2 × `hitRadius`）跟著瞄準方向轉、從 Boss 往外填滿（企劃書沒寫，使用者確認加的）。出手時鎖定方向，手上的刀換成場上的刀（`Boss/BerserkerCatFieldSword`：Boss prefab 的子物件，Awake 時脫離 Boss）每秒 18 m 飛到玩家當下的位置（最遠 7.2 m；超出場地就插在 `ArenaData.radius − wallMargin`），直接打中照原路線飛完；被格擋或盾反時彈開，插在玩家前方 1.8 m（靠 Boss 那一側）。判定是沿路線掃過的方塊（attacker = Boss 根物件，格擋方向與擊退照其他 Hazard 以 Boss 為來源），反應中。刀插地時才把刀插點交給選擇器、出招結束，接後仰回正 0.5 秒 → 丟出。
  - 刀在場上時被暈眩或轉階段打斷：選擇器呼叫 `BerserkerCatFieldSword.Recall`，刀直接回到手上（佔位，使用者確認；T42 使用者決定維持）。
  - 拔刃斬（玩家在刀插點 2.7 m 內）：預兆 = 四足衝到刀旁（`dashSpeed` 12 m/s，已在刀旁就省略，衝刺時關掉本體碰撞）+ 握柄停頓 0.25；以刀插點為圓心 2.25 m 的白圈從一開始就畫、由中心往外填。握柄時場上的刀藏起來、手上的刀出現（`BerserkerCatPoser.SetSwordHeld`）、刀周圍龜裂發光。上撩 0.12 秒，地面擊飛，命中擊飛照上斬改理毛或收刀（`tauntIfLaunched`）。站的位置由握柄姿勢的握點決定（`BerserkerCatMove.StandToGrip`），場上的刀插地時握點高度 = 握柄姿勢的握點高度（Builder 寫入）。
  - 瞬刃劍氣（2.7 m 以上）：預兆 0.5 = 消失 `vanishTime` 0.25（殘影 `BerserkerCatAfterimage`、模型藏起來 `SetHidden`、無敵、關碰撞、原地鈴鐺一響、刀周圍泛白光）+ 握柄停頓。現身時鎖定方向（瞄準玩家當下的位置），站在刀背對玩家的那一側，地上 1.8 × 10.8 m 的白色長方形從刀往外填滿；出招時劍氣（月牙）0.5 秒推到底，判定是前緣這一幀掃過的方塊（至少 0.6 m 深），反應中；地上刀痕 2 秒（第二份 GroundTelegraph）。
  - 鈴鐺（已確認事項：3D）：`Boss/BerserkerCatBell` 每幀量刀尖速度，超過 `BerserkerCatData.bellSpeedThreshold`（9 m/s）就在柄尾響（間隔至少 0.22 秒），所以所有揮刀（含 T39 延後的上斬）都會響；擲刃後仰急響、刀飛行時每 0.12 秒在刀的位置響、瞬刃劍氣消失時一響、刀被收回時一響。播放走 `AudioManager.Play3D`（最多 8 個 3D AudioSource，音量算在音效裡、暫停時停住，Logarithmic；Dec 9 起聲音是 `BerserkerCatData.bellSound` = `sfx.berserker_cat.bell`，音量 0.8、音高 ±8%、距離 4–40 m 在音效對照表）。
  - `BossImpactKind` 往後加 BerserkerHiss、BerserkerJumpLand、BerserkerThrow、BerserkerSwordStick、BerserkerVanish、BerserkerBladeWave（`CombatFeedbackData` 同名欄位、BerserkerCatAudioBuilder 合成佔位音）；拔刃斬握柄用 BerserkerScrape、上撩用 BerserkerUpswing。
  - 特效（HazardBuilder.BuildBerserkerFx，每次覆寫）：`Fx_BerserkerCrack`（裂痕，半透明材質 `Fx_AlphaBlend`）、`Fx_BerserkerCrackGlow`（握柄、消失時的發光）、`Fx_BerserkerDust`、`Fx_BerserkerSparks`、`Fx_BerserkerWave`（劍氣月牙，招式自己移動）與擲刃的圓盤網格；殘影材質 `Models/BerserkerCat/Materials/BerserkerCat_Ghost`（只在不存在時建立）。
  - 姿勢：`BerserkerCatMovePose` 往後加 ThrowWindup、ThrowRelease、JumpAir、JumpChop、DrawGrip、WaveGrip、WaveFollow；`SetMovePoseImmediate`（瞬刃劍氣現身）、`GripPosition`、`BellPosition`、`SwordInHand`。
  - F12 的招式頁能調跳斬的追蹤、起跳、劈砍、高度、落點圈、落在圈心前；擲刃的速度、最遠、彈開距離、判定半徑；拔刃斬的衝刺速度、上撩、範圍；瞬刃劍氣的消失、寬、長、推進時間、刀痕；以及各招的受擊反應等級（共通的「預兆」= 跳斬整段、拔刃斬握柄、瞬刃劍氣消失＋停頓）。
  - 背景驗收（T40）：照 T39 的做法（選擇器 `data` 設 null、F3 用 `ForceNextMove`、PreLateUpdate 壓住舉盾），每招前把 Boss 擺到指定位置、玩家 `Teleport` 到指定點並面向 Boss；跳斬的閃避是在鎖定後（0.75 秒）／追蹤中（0.3 秒）把玩家瞬移 4 m。自然打鬥是玩家一直舉盾面向 Boss、血量低於六成補滿、每 7 秒換近／中；連段 8 要模擬「記住刀插在哪裡」：進入丟出後把玩家瞬移到刀插點外 3.0 m（3.6 m 時劍氣之後是遠距離，只剩收刀）。3D 鈴鐺用 AudioManager 底下 `Sfx3D_*` 的 clip 與位置確認。Console 錯誤用 `UnityEditor.LogEntries`（internal，要反射）讀。
- 空手招（T41，選項是計畫確認過的預設與使用者確認的兩個問題）：
  - 貓爪連擊、飛撲壓制換成真招式（BerserkerCatBuilder 照 T39 的做法把 `Moves/Phase1/` 這兩份假招式資產換成真類別、資產 GUID 不變，換的時候寫入預設值）；之後還是假招式的只剩怒吼（T42）。傷害照 T39：基準 12 × 倍率，失衡值寫進資料（貓爪每下 4、飛撲不累積），規則與「丟出中 × 1.2」是 T42。
  - 貓爪連擊（`BerserkerCatClawComboMove`，丟出 → 丟出）：
    - 左爪蓄力 0.25（招式的預兆：白光、叮聲，吃簡單模式）→ 判定 0.1 → 右爪蓄力 0.2 → 0.1 → 撲抓前停頓 0.25（身體壓低）→ 撲抓 0.15 → 懲罰窗口 0.5。右爪與撲抓的蓄力用 `BossMove.Telegraph` 再閃一次白光與叮聲（招式中途的預兆，不吃簡單模式）。
    - 每下在蓄力中轉向玩家，地上的扇形邊打邊畫（從 Boss 中心量：左右爪 2.4 m、100°，撲抓 2.7 m、80°，畫在踏步後的位置），填滿那一刻開判定；每下往前 0.45／0.45／0.9 m（共 1.8 m = 2 身位，踏到玩家身前 `lungeStopGap` 0.4 m 就停）。
    - 每下 4.8 傷害、可格擋可盾反，反應小、小、中；白色三道爪痕 `Fx_BerserkerClaw`（HazardBuilder.BuildBerserkerFx）。
    - 已知：第一下直接命中時，第二下（0.3 秒後）落在玩家受擊後無敵的 0.5 秒裡（Evaded），第三下才打得到；擋下或盾反時三下都結算。使用者決定先維持（Nov 27）；T46 改成三下都打得到（見下方 T46）。
  - 飛撲壓制（`BerserkerCatPounceMove`，丟出 → 丟出，紅）：
    - 預兆 0.7 = 伏低搖臀 0.45（方向跟著玩家）＋停頓 0.25（方向鎖定；飛機耳、紅眼閃、哈氣聲；簡單模式多的預兆加在停頓）。紅光與紅色預兆聲照慣例在預兆一開始由 BossController 送（使用者確認）。
    - 地上紅色撲擊路線：寬 1.4 m、到鎖定時玩家的位置（最遠 5.4 m = 6 身位、不出場地，再加上 Boss 的前緣），整段預兆從 Boss 往外填滿。
    - 飛撲 0.15 秒貼地低撲（弧高 0.5 m），起撲留殘影（BerserkerCatAfterimage）；判定是 Boss 前緣這一幀掃過的方塊（子物件 `PounceHitbox`），反應壓制；空中與壓制中關掉本體碰撞。
    - 撲中：Boss 停在玩家後方 1.0 m，每 0.35 秒連抓一下（壓制，爪痕連閃）共 3 下，再 0.35 秒踢開（大：2.7 m 倒地），4.8 + 4.8 × 3 + 7.2 = 26.4（2.2 倍）。連抓與踢開是同一個 Hitbox 重新 Activate 在玩家的位置（照樣走 Hitbox → Hurtbox）；玩家中途不是被壓住的狀態就收手。踢開後的後搖 0.5 秒（使用者確認）。
    - 撲空：落地往前滑 1.5 m（後搖裡先快後慢），後搖 1.0 秒（懲罰窗口）。
    - 被暈眩、轉階段、倒下打斷時 End 用命中的 `HitReport.hurtbox.Pinnable` 呼叫 `ReleasePin` 放人。
  - `BerserkerCatMove` 基底加 `RoomToTarget(dir, stopGap)`（持刀招式的踏步也改用它）與 `BaseDamage`（一招裡各下倍率不同時自己乘）。
  - `BossImpactKind` 往後加 BerserkerClaw（每一爪、連抓）、BerserkerPounce、BerserkerPounceSlide、BerserkerKick（`CombatFeedbackData` 同名欄位、BerserkerCatAudioBuilder 合成佔位音）；哈氣沿用 BerserkerHiss。
  - 姿勢：`BerserkerCatMovePose` 往後加 12 個空手姿勢（ClawLeftWindup、ClawLeftStrike、ClawRightWindup、ClawRightStrike、ClawCrouch、ClawPounce、PounceCrouch、PounceLeap、PinRakeLeft、PinRakeRight、PinKick、PounceSlide）；`BerserkerCatPose.Empty` 多了上身扭轉與雙腳前後的參數。搖臀沿用 `SetHipWiggle`。
  - F12 的招式頁能調貓爪的各段時間、範圍、踏步、反應等級，飛撲的搖臀、飛撲時間、最遠、路線寬、連抓下數與間隔、連抓與踢開的倍率、踢開反應、踢開後後搖、撲空滑行；`BerserkerCatPounceData` 的最遠用 `pounceDistance`（`maxDistance` 是 BossMoveData 的選招距離）。
  - 背景驗收（T41）：照 T40 的做法（選擇器 `data` 設 null、`ForceNextMove`、PreLateUpdate 開頭壓住舉盾）。在 BerserkerCatArena 進 Play 後 Boss 會照常出招，玩家站著不動幾秒就被打死（之後所有命中都是 Ignored），所以要先 `BattleManager.Retry` 再馬上掛驅動、場景之間設 `ForcedInvulnerable`。eval 不支援 `using`，型別要寫全名；CLI 輸出的中文在終端機顯示成亂碼，存成檔案再讀。閃避是在鎖定後（0.5 秒）／鎖定前（0.2 秒）把玩家往側邊瞬移 3 m。自然打鬥：進丟出時把玩家擺到近（2.3 m）或中（4.2 m），空手動作結束時擺到刀旁 1.5 m 或離刀 4.5 m。
- 失衡、暈眩、回整、怒吼（T42，選項是計畫確認過的預設與使用者確認的四個問題）：
  - 失衡規則可替換：`Boss/IBossImbalanceRule`（`FromBossHurt`、`FromMoveHit`）掛在 Boss 根物件時，BossStagger 在 Awake 用 GetComponent 拿到，玩家打中 Boss 與招式命中結果要加多少都問它（再乘難度的累積倍率）；沒掛的 Boss 照原本的規則。招式自己呼叫的 `AddImbalance` 不經過規則。
  - 狂戰貓的規則 `Boss/BerserkerCatImbalanceRule`（BerserkerCatBuilder 掛上，接 BerserkerCatData、選擇器、場上的刀）：
    - 招式被格擋加 `BerserkerCatMoveData.blockImbalance`；盾反 × `BerserkerCatData.parryImbalanceMultiplier`（1.75）；破防、直接命中、閃過都是 0（不可格擋招的 blockImbalance 本來就是 0）。
    - 玩家打中狂戰貓：懲罰窗口內輕攻擊 +`punishLightImbalance`（5）、重擊（`DamageInfo.heavy`，PlayerAttack 的重擊帶上）+`punishHeavyImbalance`（15），窗口外 0；玩家攻擊自帶的 imbalance 與 parryImbalance 不用。
    - 刀不在手上（`BerserkerCatFieldSword.OnField`：擲刃的刀插地後到取刀技握柄前）時所有累積 × `unarmedImbalanceMultiplier`（1.2，使用者決定：格擋貓爪 4 → 4.8 也乘），擲刃本身被格擋不乘。
    - Debug 讀 `InPunishWindow`、`Unarmed`、`LastGain`。
  - 懲罰窗口：`BossMove.InPunishWindow`（virtual，預設 false）。狂戰貓招式在後搖中照資料的 `recoveryIsPunishWindow`（水平斬踉蹌 0.8、擲刃後仰回正 0.5、貓爪撲抓後 0.5、飛撲壓制只算撲空滑行 1.0：`BerserkerCatPounceMove` 覆寫 `RecoveryIsPunishWindow`）；選擇器的收刀 0.6、拔刀 1.0 也是（`BerserkerCatMoveSelector.InPunishWindow`）。使用者決定：不派生的等待、落地 0.5 秒、理毛嘲諷、踱步、其他招的後搖都不算。
  - 數值：上限 100／130、頭暈 3 秒（BossPhaseData）、3 秒後每秒 −10（BossStats），第二階段 −15（`BossPhaseData.imbalanceDecayRateOverride`）、頭暈受傷 × 2、處決照現有系統；暈眩不計入連段、回整後連段歸零（T37 已接）。轉階段時失衡值目前沒有清空（照 OIIA 的保留），企劃書的「轉階段清空」跟轉階段演出一起在 T43 做。
  - 怒吼（`BerserkerCatRoarMove`／`BerserkerCatRoarData`，回整 → 無，不計入連段，BerserkerCatBuilder 照 T39 的做法把假招式資產換成真類別、GUID 不變）：預兆 0.7 = 甩頭起身 `riseTime` 0.45（姿勢 RoarRise）＋停頓（RoarInhale）；不可格擋，所以 BossController 照慣例送紅光與紅色預兆聲，地上以 Boss 為圓心 3.6 m 的紅圈整段由中心往外填滿（使用者決定；沒有飛機耳、紅眼閃、哈氣聲）。咆哮 1.0 秒（Roar 姿勢）開頭 `pushHitTime` 0.1 秒開推開的判定（圓柱 360 度、傷害 0、反應大 = 倒地 2.7 m，走 Hitbox → Hurtbox，所以玩家照樣有受擊後無敵與 +0.02 骨頭，翻滾無敵閃得過），放 `Fx_BerserkerRoar`（HazardBuilder.BuildBerserkerFx，往外擴散的環狀衝擊波）、地上衝擊圈、一圈塵土並送 `BossImpactKind.BerserkerRoar`（輕震，佔位音 `Roar.wav`）。後搖 0.3 秒時刀放回身側。
  - 刀在場上時暈眩：使用者決定維持 T40 的佔位（刀直接回到手上）。
  - F12：Boss 頁多一區「失衡規則（狂戰貓）」（四個加值與倍率）、每個階段的「失衡衰減速度」；招式頁多「後搖是懲罰窗口（0／1）」（平衡面板的欄位可以是 bool）與怒吼的時間、半徑、反應。BerserkerCatDebugTools 的選招區多一行失衡：目前值／上限、衰減、懲罰窗口、刀不在手上、上一次累積。
  - 背景驗收（T42）：規則數值用反射直接呼叫 BossStagger 的 `HandleMoveHit`／`HandleDamaged`（自己組 HitReport、BossDamageReport），收刀與拔刀用反射呼叫選擇器的 `SetActivity`，刀不在手上用反射設 `BerserkerCatFieldSword.Current`；招式窗口照 T40 的做法（選擇器 `data` 設 null、`ForceNextMove`）每幀記 `InPunishWindow`；格擋與盾反照 T39 在 PreLateUpdate 開頭壓住舉盾；暈眩用 `BossStagger.AddImbalance(100)`；第二階段用 `BossHealth.DebugSetHealth(1201)` 再打一下。自然打鬥：玩家一直舉盾面向 Boss、每 0.8 秒對 Boss 打 12、血量低於 40 補滿，約 60 秒打完第一階段（3 次暈眩、3 次怒吼）。開打前 Boss 已經在打站著不動的玩家，先 `BattleManager.Retry` 再設 `ForcedInvulnerable`。序章的守衛用 `PrologueCutsceneFlow.DebugSkipEntrance` 開戰（BossDebugTools 的 NextPhase 在背景沒有作用）；序章前把 PlayerPrefs `BossFight.Options.SkipPrologue` 設 0、測完設回原值。

- 第二階段（T43，選項是計畫確認過的預設）：
  - 轉階段演出取代 T36 的 2 秒佔位（`Phase2.transitionTime` 留著，沒接演出時用）：BerserkerCatBuilder 在場景建 `BerserkerCatTransitionCutscene`（CutsceneDirector + PlayableDirector + `Cutscene/BerserkerCatTransitionStage`，鏡頭組 `ShotRig` 開始播時擺到狂戰貓腳下、朝向照狂戰貓）與跳過提示 `BerserkerCatSkipPrompt`（`GuardianChallengeBuilder.BuildSkipPrompt` 共用），接到 BattleManager 的 `transition`。Timeline `Timelines/BerserkerCat/Transition.playable`（5.1 秒，只在不存在時建立）：鏡頭跪地中景 → 臉部特寫 → 仰拍咆哮 → 舉刀，最後 0.6 秒混回戰鬥視角；提示點（`CutsceneCue` 往後加的 BerserkerPupils 1.5、BerserkerRoar 2.4、BerserkerBladeGlow 3.5）交給 Boss 根物件的 `Boss/BerserkerCatTransition`。
  - `BerserkerCatTransition`：Boss 進入 Transition 時面向玩家、單膝跪地插刀（Poser.SetStunned）；SlitPupils 紅眼細瞳、Roar 全身炸毛加咆哮（推開：`TransitionPush` 子物件的 Hitbox，半徑 `BerserkerCatData.transitionPushRadius` 3.6、反應大、傷害 0，走 Hitbox → Hurtbox）、IgniteBlade 舉刀、鐵殼炸開換成血月刃；換到 `enragedFromPhase`（2）以後的階段時外觀一次到位（跳過演出、沒接演出、重試都一樣）。它加在選擇器之後（轉階段時選擇器先換回無，這裡才跪地）。
  - 轉階段時失衡值清空：`BossPhaseData.resetImbalanceOnTransition`（BossStagger 在 Transition 時看要進入的階段），狂戰貓 Phase2 打開，OIIA 貓照舊保留。連段歸零是 T37 就有的。
  - 「看過轉階段」依 Boss id（使用者確認：OIIA 貓與狂戰貓分開記），同一次執行第二次起可以長按跳過。
  - 階段倍率在 `BossPhaseData` 的「階段倍率」（預設 1 = 不改，只有狂戰貓讀；Builder 對 Phase2 只寫一次）：前搖 `windupScale` 0.8（每一段各自縮、本來 ≥ `windupFloor` 0.2 的段不低於 0.2）、架式維持 `holdScale` 0.7、後搖與懲罰窗口 `recoveryScale` 0.75（本來 ≥ `recoveryFloor` 0.5 的不低於 0.5，短於 0.5 的不變）、收刀與拔刀也算懲罰窗口（0.6 → 0.5、1.0 → 0.75）、權重表上 `holdWeightScaled` 的架式（右後、落地）的收刀／拔刀權重 × `holdWeightScale` 0.5（只乘表上的值，連段遞增 +10 不乘）。招式用 `BerserkerCatMove.Windup`／`Recovery`／`SplitTelegraph`（預兆分兩段的招各自縮：飛撲、怒吼、瞬刃劍氣、回旋擲刃、狂嵐旋斬），簡單模式的加值加在倍率之後。`BerserkerCatMoveData.phaseScaling` 關掉的不縮：第二階段新招（數值本來就是第二階段的）與跳斬（鎖定時間不變）。
  - 權重表：第二階段的候選加在同一張表（新招的資料 `phase` 是 2，第一階段自動排除；落地 → 跳斬是候選的 `minPhase` 2），Builder 只補一次。右後 近 狂嵐 20、回旋 15，中 回旋 25、狂嵐 20，遠 回旋 40；上 近 回旋 10、中 20、遠 30；落地 近 狂嵐 25、跳斬 20，中 跳斬 40、狂嵐 25，遠 跳斬 50、狂嵐 10（使用者確認的預設）。
  - 回旋擲刃（`BerserkerCatBoomerangMove`，上／右後 → 右後，不進入丟出、不受擲刃一次連段限制、不算「刀不在手上」）：後仰 0.25 → 停頓 0.25 → 擲出；場上的刀（`BerserkerCatFieldSword.Boomerang`）去程 0.75 秒沿二次曲線在一半時穿過玩家的位置、飛到玩家後方 2.7 m 再隨機往一側偏 1.8 m 的折返點，回程 0.75 秒往另一側彎回 Boss 手上（每幀追著手）；去程、回程各 Activate 一次判定，這時判定的攻擊方是刀自己（格擋方向與擊退以刀為來源，Filter 排除 Boss 自己）：從背後飛回來時面向 Boss 舉盾擋不到、要轉身。被格擋照樣飛完。地上的白圈跟著刀（就是判定），回程折返前 0.3 秒再閃一次白光與叮聲；刀飛行時 Boss 以 1.2 m/s 逼近、殘影、鈴鐺照舊每 0.12 秒在刀的位置響。每段 12、反應中、失衡 10；接刀 `BerserkerCatch`、後搖 0.3。`BerserkerCatFieldSword.AwayFromHand` 是「刀不在手上」（失衡規則改看它），`OnField` 照舊含回旋。
  - 狂嵐旋斬（`BerserkerCatWhirlwindMove`，落地／右後 → 上，冷卻 20）：蓄力 0.45 → 停頓 0.25（刮地火花、尾巴炸毛、鈴鐺連響）→ 旋轉 3 圈（每圈 0.35 秒、先推進 1.35 m、最後 0.1 秒在落點開半徑 2.4 m 的圓形判定）→ 上撩收尾（扇形 3.8 m、60°）。每圈的方向在前一圈開始時決定（往玩家轉，每秒最多 60°），白圈也在那時畫在那一圈的落點（每圈約 0.6 秒預警），收尾的扇形在第三圈開始時畫；判定在畫出來的圈上（Boss 被玩家擋住推不到也一樣）。每圈 9.6、反應中、格擋只推 0.45、失衡 8；收尾 19.2、極大、失衡 20、不加畫面停頓（只有上斬開放）、命中擊飛照上斬改理毛或收刀（`tauntIfLaunched`；T46 使用者確認維持）。一招裡每一下的失衡不同，招式在 `DamageInfo.imbalance` 帶這一下的值，失衡規則讀它（0 = 照資料的 blockImbalance）。沒派生（選了收刀／不派生或連段達上限）時頭暈搖晃 1.2 秒（`BerserkerCatMoveData.dizzyIfNoFollowUp`，選擇器的 `Activity.Dizzy`，懲罰窗口）再回到無，取代「維持 → 收刀」。已知：一圈直接命中時下一圈（含收尾）落在受擊後無敵裡；T46 使用者決定維持（貓爪改了，這招沒改）。
  - 連續跳斬：跳斬第二階段也能從落地啟動（同招最多連續 2 次照 T37 的規則）；從落地啟動時追蹤 `chainTrackTime` 0.4 秒、鎖定照樣 0.5 秒（預兆 0.9）。水平斬第二階段預兆開始時 `extraTurnChance` 30% 轉 `extraTurns` 2 圈：判定窗 × 圈數（同一個目標只打一次）、每圈一次環狀刀光，預兆與後搖不變。
  - 第二階段外觀（BerserkerCatPoser「第二階段外觀」：`SetFurBristle`／`SetPupilsSlit`／`SetBladeAwakened`／`SetEnraged`）：全身炸毛（外觀模型放大 `bristleScale` 1.1，碰撞與判定範圍不變；背、肩、頭的毛刺；尾巴一直蓬著，角度照舊是招式提示）、紅眼細瞳、血月刃（Dec 24，見「狂戰貓的模型」）。紅色火星由刀自己冒，瞬刃劍氣前緣另外帶幾顆，只是點綴；不可格擋照舊只看紅光、紅眼閃與哈氣聲。新部件預設關著、材質 `BerserkerCat_Pupil`／`BerserkerCat_Crack` 只在不存在時建立。
  - `BossImpactKind` 往後加 BerserkerCatch、BerserkerWhirl、BerserkerRage（`CombatFeedbackData` 同名欄位，BerserkerCatAudioBuilder 合成佔位音）；轉階段咆哮沿用 BerserkerRoar。
  - F12：Boss 頁每個階段多「階段倍率」七個欄位與「轉階段（狂戰貓）」一區（推開半徑、時間、反應）；招式頁多「套用階段倍率」、狂嵐旋斬的頭暈搖晃、跳斬的連續第二次追蹤、水平斬的多轉機率與圈數、回旋擲刃與狂嵐旋斬的時間、範圍、反應。BerserkerCatDebugTools 的動作多「頭暈搖晃」。
  - 背景驗收（T43）：照 T40 的做法（選擇器 `data` 設 null、`ForceNextMove`，PlayerLoop 的 PreLateUpdate 開頭插一段壓住舉盾；回旋擲刃的回程另插一段讓玩家面向場上的刀）。進 Play 後 Boss 會先把站著的玩家打死，先 `BattleManager.Retry`、新場景的玩家一出現就設 `ForcedInvulnerable`。轉階段用 `BossHealth.DebugSetHealth(1201)` 再打一下，推開要把 Boss 擺回場中心（Boss 在場邊時玩家被推到牆上，看起來像沒推開）。script eval 的程式碼裡不能有中文（註解也不行），會編譯失敗。
- 終結技墜月（T44，選項是計畫確認過的預設）：
  - 觸發與流程在 Boss 根物件的 `Boss/BerserkerCatFinisher`（BerserkerCatBuilder 的 partial `BerserkerCatFinisherBuilder` 建），數值全在墜月招式的資料 `Moves/Finisher/Moonfall.asset`（`BerserkerCatMoonfallData`，只在不存在時建立）。不沿用 OIIA 的 entryMove。
  - 鎖血：開打起 `BossHealth.HealthFloor` = 血量上限 × `triggerHealthRatio`（25% = 600），力竭開始才解除。第二階段起（`triggerPhase`）血量到鎖血線就記下，等目前的招打完才觸發（Idle／ChooseMove：選擇器的收刀、等待、踱步不算招，直接觸發）；暈眩中就等暈眩結束，跳過回整與怒吼。整場只觸發一次。觸發到力竭 Boss 無敵（`BossHealth.Invulnerable`）、失衡凍結（`BossStagger.Frozen`）。
  - 每一段用 `BossController.StartScriptedMove(move, MoveChoiceSource.Finisher)`（`Finisher` 往後加）出，段與段之間 `SuspendCombat`（選擇器不會插招）：
    1. 歸位：怒吼的另一份資料 `Moves/Finisher/Return.asset`（`BerserkerCatRoarData.leapToCenter`：先面向玩家後躍到場地中央 0.5 秒，甩頭 0.25 + 停頓 0.25 + 咆哮 0.4 + 0.1 = 1.5 秒，紅圈 3.6 m 推開倒地）。
    2. 三裂：平常的跳斬三次（一般傷害，間隔 `crackGap` 0.4 秒）。`BerserkerCatJumpSlashMove.LandingFilter` 把落點限制在離場地邊緣 3.6 m 以內、跟已有岩板至少 5.4 m（推開，推不開就在已有岩板周圍找最近的合格點），落地時送 `OnLanded`，Finisher 在圈心掀起一塊岩板（`Boss/BerserkerCatSlab`：寬面朝場地中心，0.3 秒後 0.5 秒破土，碰撞在長好時才開；還沒長出來時玩家站在腳底就沿厚度方向挪開）。
    3. 升月 → 月巡 → 墜月 → 落回中央：`Boss/Moves/BerserkerCatMoonfallMove`（見下）。
    4. 力竭：解除鎖血與無敵、`BossStagger.FillImbalance` 填滿、`BossController.Stun(exhaustStunTime 5)`，之後照選擇器回整 → 怒吼 → 無。
    Boss 倒下（含 F6）時中止：岩板崩解、狀態還原（`BerserkerCatFinisherCue.Aborted`）。
  - 墜月招式（**這一條是 T44 的原版，已經改掉**，現在的流程與外觀見下方「墜月演出改版」）：升月 2 秒（預兆，不送預兆閃光）手上的刀換成刀月（`Boss/BerserkerCatMoon`，Boss prefab 的子物件、Awake 時脫離）垂直飛到場地中央上空 `moonHeight` 21 m、長成血紅的月；結束時 Boss 隱入黑暗（模型藏起、兩點紅色貓眼 `FinisherEyes`、關本體碰撞、`BossController.SetLockable(false)`）。月巡 8 秒（試玩回饋 2 起 5.2 秒）：刀月從中央上空移到邊緣再沿邊緣上空繞 180 度（方向隨機，從離玩家最遠的一側開始）；Boss 在黑暗中繞著玩家 7 m 潛伏，玩家被月光照到連續 1.5 秒就現身撲擊（伏低搖臀 0.45 → 停頓 0.25、紅光、紅色路線、哈氣，飛撲 0.2 秒最遠 8 m，基準 × 0.8 = 9.6、反應中、不壓制、不可格擋；路線上有岩板就停在板前「哚」愣住 0.8 秒），撲完回到黑暗、冷卻 1 秒。定位 1 秒：刀月移到離玩家最遠的場地邊緣。倒數：先在整個場地 0.5 m 取樣，從月光照到的點跑到最近的影子要幾秒（跑速 = `BossController.TargetRunSpeed`，BattleManager 每幀從玩家的數值轉送），+ 0.5 秒反應超過 3 秒就拉長（最多 6 秒）；鈴響三聲（3D 鈴鐺在刀月的位置，每聲月亮亮一級）。第三聲判定一次，Boss 現身在刀月上握刀，0.15 秒（遊戲時間；BattleManager 這時放 0.3 倍慢動作 0.5 秒）後月牙劈下：蓋住全場的 Hitbox（`BerserkerCatMoon.StrikeHitbox`，Filter 只讓判定沒被擋住的目標通過），傷害 9999、`ignoreDefense`＋`ignoreInvulnerability`（格擋、翻滾、F2 都沒用，使用者確認）；岩板炸碎（Dec 3 起，見下方「墜月的調整」；Boss 倒下中止時才是沉回地下）。之後 0.6 秒落回中央（避開玩家）。
  - 影子判定與畫面一致（Dec 4 起光源換成爆炸點，見下方「墜月演出改版」）：判定 = 刀月中心到玩家胸口（腳底 + `chestHeight` 1.0 m）的線段被岩板的碰撞擋住。畫面上的影子由刀月中心的聚光燈（即時陰影，張角每幀算成剛好蓋住場地）投出，燈只投渲染層 5（Tags and Layers 的「Light Layer 5」，`ShadowRenderingLayer`）的影子：岩板外觀不投影子，另有一個只投影子的方塊（`ShadowsOnly`，高度 H(h − c)/(H − c)，H 刀月高、h 岩板高、c 胸口高），這樣地上的影子剛好是「胸口被擋住」的範圍；岩板邊緣另畫冷藍描邊（同一個範圍的凸包）。試玩回饋 2 起岩板是不規則的岩石，影子網格是同一個網格（見下方「試玩回饋 2」）。樹與其他佈景不投月光的影子。
  - 場地轉暗：Cutscene 層的 `BerserkerCatFinisherStage`（場景物件，接主光）只訂閱 `BerserkerCatFinisher.OnCue`：升月那段秒數內主光、環境光、霧、漸層天空（執行期材質複本）轉為暗紅與黑，加一層全域 Volume（濾色、曝光、暗角）；Dec 3 起熔岩山頂的熔岩發光（`lava`：GlowPulse.SetFade）跟著熄掉、火星停噴；每聲鐘再紅一級，爆炸時白光一閃，Boss 摔下來（`Fall`）或中止時恢復。
  - BattleManager（`finisher` 欄位，OIIA 貓留空）：觸發 → `BattleState.Ultimate`，力竭 → 回到 `Phase2`（狂戰貓沒有狂暴）；升月時音樂淡出、力竭時 `RestartBattleMusic`；縮成亮點（`Judged`）時放慢動作（`BattleSettings.finisherSlowMotionScale/Time`），爆炸（`Strike`）那一刻恢復全速。即死的判定開著時（`BerserkerCatFinisher.LethalWindow`）倒下 = 月落：`BattleSession.SetRetryPhase`、畫面定格 `moonfallFreezeTime` 0.5 秒（timeScale 0）後出戰敗畫面，`BattleResult.moonfall` = true。
  - 月落畫面：BattleResultUI 的戰敗那一組換成全黑背景（`dimImage`，BattleUIBuilder 接）、大字「月落」（`BattleUIData.moonfall*`，不轉色）、中字與簡單模式提示不顯示，重試按鈕「從第二階段重試」。
  - 從第二階段重試（使用者確認：只有墜月即死記下）：`BattleSession` 依 Boss id 記「重試從第幾個階段開始」；`Retry` 先 `MarkRetrying`，BattleManager.Start 用 `TakeRetryPhase`（是重試就回傳記下的階段，不是重試就清掉）。從那個階段開打時 `BossHealth.SetStartHealth`（那個階段的門檻 1200）＋`BossController.StartBattleAtPhase`，不播開場與轉階段，流程狀態直接 Phase2。之後每次重試都從第二階段開始，直到打贏（`ClearRetryPhase`）或從休息區、標題畫面進來。死在三裂或月巡的一般傷害是一般的戰敗（菜），照常從頭開始。
  - `BossImpactKind` 往後加 BerserkerSlabRise（破土）、BerserkerMoonRise（升月）、BerserkerHeartbeat（月巡的心跳）、BerserkerSlabBonk（哚）、BerserkerMoonfall（劈下的重拍）、BerserkerSlabBreak（岩板崩解，Dec 3 起是炸碎的爆炸聲），`CombatFeedbackData` 同名欄位、BerserkerCatAudioBuilder 合成佔位音。
  - Debug：F1 在第二階段把血量設到墜月門檻 + 1；F3 指定歸位或墜月 = 不管血量觸發整個墜月（`BerserkerCatFinisher.DebugTrigger`）；F6 先解除鎖血（`DebugDisarm`）。BerserkerCatDebugTools 的選招區多一行墜月：流程、鎖血線、三裂第幾次、各段時間、玩家在不在影子裡、被照到的秒數、撲擊與撞岩板次數、倒數與最遠跑到影子的秒數、第三聲的判定。F12 招式頁「[2] 墜月」能調觸發比例、三裂、岩板、刀月、月巡、判定、撲擊；「[2] 墜月・歸位」能調後躍。
  - 延後：鏡頭（歸位拉遠、升月仰拍）照 T39／T40 的慣例延到 T45（已做，見下方 T45）；月光區的紅色微塵、「全樂團重拍」是佔位音；Boss 躍上刀月的剪影只是把模型擺到刀月下方。簡單模式的倒數與月巡門檻 T46 起各 +0.5 秒（`DifficultyModifiers.moonfallCountdownBonus`／`moonlightExposureBonus`），跳斬照常吃預兆加值。
  - 背景驗收（T44）：驅動是專案外的 C# 檔用 `unity command run_script --file … --entry T44Driver.Start` 編譯執行（`EditorApplication.update` 掛 IEnumerator；比 eval 好寫多步驟，裡面一樣不能有中文），結果寫進專案外的 log；Console 的中文是 cp950，用 Python 解碼讀。進 Play 後先 `BattleManager.Retry`、新場景一出現就設 `ForcedInvulnerable`（墜月照樣劈得死）。第二階段用 `DebugSetHealth(1201)` 再打一下；鎖血用 `DebugSetHealth(640)` 再打；倒數開始時用 `Shadowed` 取樣挑一個影子裡（或月光下）的點把玩家 `Teleport` 過去；影子一致性是在 6000 個隨機地面點比「刀月 → 胸口被岩板擋住」與「刀月 → 地面點被影子方塊擋住」；截圖用停用的 Camera `Render` 寫 PNG。

- 登場演出、鏡頭與音效規範（T45，選項是計畫確認過的預設）：
  - 登場（企劃書「登場」）：BerserkerCatBuilder 的 partial `BerserkerCatIntroBuilder` 在場景建 `BerserkerCatIntroCutscene`（CutsceneDirector + PlayableDirector + `Cutscene/BerserkerCatIntroStage`，固定位置的演出鏡頭組 `ShotRig`）與字卡、跳過提示的 Canvas `BerserkerCatIntroUI`（`IntroCutsceneBuilder.BuildUI` 共用），接到 BattleManager 的 `intro`（戰鬥 UI 照 OIIA 接字卡、HUD 與 Boss 血條滑入）。Timeline `Timelines/BerserkerCat/Intro.playable`（10.5 秒，只在不存在時建立）：遠景（狗從出生點往北走 4 m，`ActorWalk` Hold）→ 頭部特寫（耳朵轉動）→ 側面低角度全身（伸懶腰、打哈欠）→ 拔刀扛肩 → 仰拍咆哮（8.7 秒字卡「BOSS FIGHT／狂戰貓」、8.6 秒 `MusicCue` 播戰鬥音樂〔場景沒有指定 battleMusic 時沒聲音〕）→ 9.9 秒放下刀成「無」，最後 0.7 秒混回戰鬥視角。`CutsceneCue` 往後加 BerserkerIntroEar／Stretch／Yawn／Draw／Shoulder／Roar／Ready，Stage 轉成 Boss 根物件 `Boss/BerserkerCatIntro` 的步驟（開始播時 BeginSleep、演出結束或跳過時 Finish）。字卡與長按秒數在 `ScriptableObjects/Cutscene/BerserkerCatIntroSettings.asset`（只在不存在時建立）。登場的咆哮不推開（玩家在 11 m 外），演出鏡頭沒有 ImpulseListener 所以不震（照 OIIA 開場）。
  - 跳過：照 OIIA 與 T43，同一次執行看過一次（`BattleSession.IsIntroSeen(boss id)`，開始播就算看過）之後長按跳過；沒有 SkipTarget 標記，跳過直接到結尾（狗 Hold 在走位終點、狂戰貓回到「無」）。墜月即死後從第二階段重試照舊不播登場。
  - 姿勢：`BerserkerCatAction` 往後加 Sleep（`sleepPose`：趴在橫放地上的刀上，呼吸起伏）；`BerserkerCatMovePose` 往後加 IntroStretch、IntroYawn、IntroDraw（扛肩用左上架式）；`TwitchEar` 耳朵轉動；佔位模型的頭加了下巴 `Jaw` 與嘴巴裡面 `MouthInside`，姿勢的 `mouthOpen` 張嘴（打哈欠、怒吼與轉階段的咆哮都會張嘴，只改外觀）。重建 prefab 會蓋回程式裡的姿勢。
  - 鏡頭重點（企劃書「鏡頭重點」與墜月的「視覺與音效」）：CameraController 的構圖偏移（`SetFraming(key, CameraFraming, 淡入)`／`ClearFraming(key, 淡出)`，各來源 SmoothStep 淡入淡出後相加：自由視角的距離與看的點、鎖定視角目標設定的距離與俯仰都加上，自由視角的俯仰加變化量、玩家照常能轉；真實時間，timeScale 0 時停住；沒人登記時完全不動，OIIA 貓、序章沒有）。觸發的是 Cutscene 層的場景物件 `BerserkerCatCameraCues`（只訂閱 BossController、BossStagger 與墜月的事件），數值在 `ScriptableObjects/Cutscene/BerserkerCatCamera.asset`（BerserkerCatCameraData，欄位攤平，F12「Boss」頁「鏡頭重點（狂戰貓，T45）」能調；BalancePanelBuilder 把它加進 extraRoots）：上斬被格擋（盾反不算）拉遠 1.5 m、0.2 秒淡入、維持 0.6 秒、0.5 秒還原；上斬命中擊飛（直接命中或破防）拉遠 1.5 m、看的點往上補玩家離地高度的一半，落地後 0.4 秒還原；跳斬（含三裂）選定時俯仰 −10°、看的點 +1.5 m，落地（`BerserkerJumpLand`）0.4 秒還原；狂嵐旋斬選定時拉遠 3 m、俯仰 +8°，招式結束還原；暈眩（含力竭）拉近 1 m；墜月觸發拉遠 6 m、俯仰 +15°，三裂第一跳還原；擲刀之後的鏡頭 Dec 25 重做，見下方「墜月演出改版」。轉階段、Boss 倒下時全部收掉。
  - 跳斬落地的強烈震動 0.3 秒：`FeedbackCue.shakeDuration`（0 = 用共用的 `CombatFeedbackData.shakeDuration`；FeedbackEmitter 每次播前設定 ImpulseDuration），只有 `berserkerJumpLand` 設 0.3（Builder 只寫一次），OIIA 貓的都是 0、照舊。
  - 音效規範（企劃書「音效提示規範」）：低沉呼嚕 `BossImpactKind.BerserkerPurr`（2D，已確認事項只有鈴鐺是 3D）由 Boss 根物件的 `Boss/BerserkerCatPurr` 每 `BerserkerCatData.purrInterval`（2.5 秒，F12「音效（狂戰貓，T45）」）送一次：選擇器在踱步、喘息、理毛嘲諷，登場睡覺，墜月的月巡；一進入就先響一次。登場打哈欠 `BerserkerYawn`、拔刀沿用刮地聲（鈴鐺照刀速自己響）、咆哮沿用 `BerserkerRoar`；佔位音 `Purr.wav`、`Yawn.wav`（BerserkerCatAudioBuilder）。檢查過：哈氣只在不可格擋的跳斬、飛撲壓制、月巡撲擊；怒吼不可格擋但沒有哈氣是 T42 使用者的決定；刮地聲在上斬、水平斬、狂嵐旋斬；咆哮在怒吼與轉階段。
  - 沒做（維持 T44 的佔位）：月光區的紅色微塵、「全樂團重拍」、Boss 躍上刀月的剪影。
  - 背景驗收（T45）：驅動照 T44 用 `unity command run_script --file <專案外的 .cs> --entry …`（`EditorApplication.update` 掛 IEnumerator，支援巢狀），進 Play 後 Play 模式要好幾秒才回報 playing，第一次的登場可能已經播了一段。登場每段用 `PlayableDirector.time` 對時截圖（停用的 Camera 複製 Main Camera 的設定後 `Render`），記 `BerserkerCatIntro.LastStep`、姿勢、張嘴、玩家位置；重試後 `CanSkip`、反射呼叫 CutsceneDirector 的 `Skip`。鏡頭偏移讀 `CameraController.Framing`：選擇器 `data` 設 null 再 `ForceNextMove`（要等 Boss 回到 Idle／ChooseMove 再強制，不然那一招不會出），上斬格擋照 T39 在 PlayerLoop 的 PreLateUpdate 開頭壓住舉盾；暈眩用 `BossStagger.AddImbalance`；墜月用 `BerserkerCatFinisher.DebugTrigger`（玩家會被劈死，之後的測試照樣能跑）；落地震動長度讀 Boss 的 CinemachineImpulseSource。測前備份 `save*.json` 與 LastSlot，序章前把 `BossFight.Options.SkipPrologue` 設 0、測完設回。

- 平衡與收尾（T46，使用者確認的預設）：
  - 玩家被擠出場地（T43 發現、T46 修）：Boss 的實心碰撞把靠牆的玩家壓住時，CharacterController 去穿透會把人從約 1 m 厚的隱形牆擠出去（重現：玩家在半徑 15.6、Boss 中心擺到 15.45 → 玩家到 17.2 m）。`ArenaData.bossWallClearance`（預設 0，OIIA 貓與大樹守衛照舊）加在身體半徑外面，`BossController.ClampToArena(pos)`（一個參數的版本，只用在 Boss 本體的位置）與 `WallMargin` 都扣它；狂戰貓的 `Boss/BerserkerCat/Arena.asset` 是 1（≥ 玩家身寬 0.9），Boss 中心最多到 14.45 m。飛撲壓制與月巡撲擊的路線終點也改用 `WallMargin`。兩個參數的 `ClampToArena(pos, margin)`（落點圈、刀插點這類「點」）不變。驗收：Boss 直接擺到上限壓在靠牆的玩家身上，一圈 144 個位置最遠 15.98 m（牆 16.2）；每招在場邊強制出一次，玩家都在 15.8 m 以內。玩家那邊沒有另外加「出了場地就拉回來」的保險。
  - 貓爪連擊三下都打得到（使用者決定）：`DamageInfo.ignoreHitInvulnerability`（`WithIgnoreHitInvulnerability`）讓那一下不理受擊後的 0.5 秒無敵（翻滾無敵、F2、強制無敵照常）；`BerserkerCatClawComboData.followUpsIgnoreHitInvulnerability`（`ClawCombo.asset` 開著，F12 招式頁可關）只套在第 2、3 下。狂嵐旋斬維持現狀（三圈加收尾全中是 48），收尾命中擊飛照上斬改理毛或收刀（使用者確認）。
  - 簡單模式的狂戰貓：通用修正照舊（翻滾無敵 +0.1、盾反 +0.05、失衡 ×1.15、衰減 ×0.85、每招開頭的預兆 +0.15），`DifficultyModifiers` 另加 `moonfallCountdownBonus`（墜月鈴聲倒數，加在「跑得到影子」拉長之後）與 `moonlightExposureBonus`（月巡被照到幾秒才撲），`Difficulty.asset` 的簡單都是 0.5、困難 0。
  - 傳送門入口（使用者決定）：`BerserkerCat.asset` 維持 developerOnly（在前景試玩過再開放；Dec 4 改成擊敗 OIIA 貓解鎖，見上方「入口」），首通獎勵技能點 ×3（跟 OIIA 貓一樣，沒有新裝備）。
  - F12 每場紀錄：`IBattleDebugTarget` 加 `DebugHasBerserk`（狂戰貓、序章 false）與 `DebugTargetTime`（`BattleSettings.balanceTargetTime`：OIIA 貓「4:00–5:00」、狂戰貓「5:00–6:00」，使用者定的目標）；`[Balance]` 那一行與「計時」頁用 `DebugUltimateName`（墜月）、沒有狂暴就不列；從第二階段重試的那場也會記（標「從第二階段重試」）。
  - 連段 10–12：權重照企劃書不改（使用者決定）。用 `Stances.asset` 的權重與選擇器的規則做蒙地卡羅（`第二階段、上斬被擋`），每次連段出現的機率約：10 = 0.7–0.9%、11 = 0.13–0.19%、12 = 0.14–0.21%（近、中距離），也就是第二階段每 120–150 次連段一次 10、每 500–800 次一次 11／12；一場的第二階段約 30–40 次連段，所以自然打鬥很少看得到。背景驗收是在執行期的權重表複本上每次換架式時只留下一個候選，讓選擇器自己走完三條連段（11 在第 6 招達上限後照規則拔刀 → 收刀）。
  - 試玩清單：`docs/playtest-checklist-berserker-cat.md`（格式照 `docs/playtest-checklist.md`），第 6 節是背景模擬的數據。
  - 背景驗收（T46）：驅動照 T44／T45 用 `unity command run_script`，共用的 coroutine 執行器加在每個驅動檔前面（`run_script` 一次只編一個檔）。模擬玩家是 PlayerLoop 的 PreLateUpdate 開頭插一段，用反射呼叫 PlayerController 的 `TryStartRoll`、`StartLightAttack`（`bufferedAttack` 接下一段）、`TryStartExecution`、`TryStartHeal`，舉盾照 T39 壓住 `IsBlocking`／`blockStartTime`（盾反的那幾次 `blockStartTime` 每幀設成 0.03 秒前），走路直接 `CharacterController.Move`；白光預兆時舉盾面向 Boss（回旋擲刃面向場上的刀），紅光預兆時在預兆結束前 0.15 秒側翻，懲罰窗口與暈眩時攻擊／處決，墜月時用 `BerserkerCatMoonfallMove.Shadowed` 找最近的影子走過去。每次挑戰前 `BattleSession.ClearRetryPhase("berserker_cat")`（不然墜月即死之後都從第二階段開始）；簡單模式用 `GameOptions.SetDifficulty` 再 Retry，測完設回困難。勝利會寫進真的存檔（首通獎勵），測前備份 `save*.json` 與 LastSlot。

- 試玩回饋 1（Nov 30，使用者第一次前景試玩後；不是 T 編號任務，選項是使用者確認的預設）：
  - 鈴鐺：`BerserkerCatBell.Ring` 只在 `GameOptions.BerserkerBellSoundOn`（開發者模式開著而且勾了「狂戰貓鈴聲音效（測試）」，PlayerPrefs `BossFight.Options.BerserkerBellSound`，預設 `GameOptionsData.defaultBerserkerBellSound` 關）時響；沒有 Debug 程式的正式 build 一律不響。只關聲音，其他（刀的位置、急響的時機）不變。勾選框是設定頁「略過序章」下面一列（PauseMenuBuilder 的 `BuildSkipToggle` 共用，設定頁加高一列、整組往上半列）；Bell 的 `options` 由 BerserkerCatBuilder 與 PauseMenuBuilder.Wire 接。
  - 格擋與盾反（所有 Boss）：佔位音改成刀碰撞的高頻聲（PlaceholderAudioBuilder 的 `sfx.player.block`／`sfx.player.parry`，沒有低頻悶響），`CombatFeedback.asset` 的格擋音量 1、震動 0.25，盾反震動 0.4。PlayerFeedback 在格擋（藍）、盾反（金，大 1.3 倍）時在盾前 `guardRingForward` 0.6 m、胸口高度放 `Fx_GuardRing`（HazardBuilder.BuildExtraFx：立在 XY 平面、面向攻擊來源 `DamageInfo.sourcePosition`；實心圓半徑 0.4、圓環 0.5–0.9；0.4 秒，前一半放大到 1.25 倍、後一半淡出），CombatFeedbackBuilder 接到角色 prefab。這是使用者要的回饋，不是新的畫面停頓。
  - 狂戰貓的失衡規則：玩家打中狂戰貓時先加玩家攻擊自帶的 `DamageInfo.imbalance`（跟 OIIA 貓、大樹守衛一樣：輕 3、重擊 15），懲罰窗口內再加 +5／+15；盾反照舊是招式的 blockImbalance × 1.75（parryImbalance 不用）。
  - 舉盾（所有 Boss）：按下舉盾的那一幀（`WasPressedThisFrame`）`PlayerController.CanBlockCancel` 為真就 `CancelForBlock`：揮刀判定結束（`hitEnd`）後的後搖、翻滾無敵段之後、啃骨頭（已回的血留著、骨頭照樣用掉）、中硬直、倒地後的起身；揮刀前搖與判定中、處決、擊飛、倒地躺著、被壓制、破防不行，蓄力照舊在 HandleActionInput 取消。舉盾不再要求站在地上（空中也能擋）。
  - 狂戰貓的攻擊：`BerserkerCatData.telegraphScale`（1.1；1.1.1 起改回 1.0，見下方「試玩回饋 3」）乘在 `BerserkerCatMove.Windup` 上（跟階段倍率相乘，跳斬、第二階段新招這些不套階段倍率的也乘）；`BossController.CurrentMoveSource` 是 Finisher（墜月流程出的歸位、三裂、升月）時不乘。基準傷害 12 → 14.4。擲刃、回旋擲刃、墜月（`Moves/Finisher/`）以外每招的水平範圍 × 1.5（reach、areaRadius、waveWidth／waveLength、swipeReach／pounceReach、pathWidth、pushRadius、spinRadius／finisherReach；判定高度不變）。`Stances.asset` 每一格跳斬 +5。F12「Boss」頁有「預兆倍率」。
  - 回旋擲刃被格擋：刀飛行中（去程或回程）被普通格擋 → `BerserkerCatFieldSword.Deflect` 落在格擋的位置（離場地邊緣 `dropWallMargin`），插地時出招結束、`BerserkerCatMoveSelector.OverrideNextEndStance(Thrown, 刀落地)` 讓 Boss 進入丟出（刀不在手上 × 1.2、照丟出接空手招或取刀技）；被盾反 → `BerserkerCatFieldSword.Reflect`（狀態 Reflected：刀直立旋轉、轉軸平行地面，`reflectTime` 0.5 秒沿弧高 `reflectArcHeight` 1.5 m 的拋物線飛到 Boss 胸口；判定只打 Boss 自己，攻擊方是刀）打中 Boss `reflectDamage` 24 後回到手上（`OnReflectHit`），出招結束、頭暈搖晃 `reflectStagger` 1.0 秒（選擇器的 Dizzy，懲罰窗口）再回到無。這兩種情況沒有接刀的後搖。招式先回報命中（失衡照回旋擲刃本身算：格擋 +10、盾反 +17.5，不乘空手倍率），回報裡盾反讓失衡滿而暈眩時刀直接收回、不再落地或飛回。F12 招式頁能調飛回的時間、弧高、傷害、硬直。
  - 背景驗收（試玩回饋 1）：驅動照 T44／T45 用 `unity command run_script`（**同一個檔案改過再跑可能還是舊的編譯結果**，改了就換檔名與類別名稱），找玩家要排除 EditorOnly 的預覽模型（`FindObjectsInactive.Exclude`）。舉盾照 T39 在 PlayerLoop 的 PreLateUpdate 開頭壓住 `IsBlocking`／`blockStartTime` 並面向來源（回旋擲刃面向場上的刀）；中斷舉盾是反射呼叫 `CanBlockCancel`／`CancelForBlock`，另外用 `InputSystem.QueueStateEvent` 按滑鼠右鍵試過揮刀後搖中與空中都能舉盾；雙圓用 `GameObject.Find("Fx_GuardRing(Clone)")` 讀位置、朝向與縮放；鈴聲數場景裡正在播鈴聲 clip 的 AudioSource。開發者模式與鈴聲偏好是真的 PlayerPrefs，測完設回。

- 試玩回饋 2（Dec 3，使用者第二次前景試玩後；選項是使用者確認的）：
  - 跳斬的派生（上斬被格擋 → 跳斬 +20）：使用者決定先不改。
  - 墜月的岩板從方塊改成不規則的形狀（Dec 25 起是三塊石碑 `SM_MoonStele`，見下方「墜月演出改版」）：碰撞、影子判定、投影子用同一個網格，任何形狀的地上影子都剛好是「胸口被擋住」的範圍（`ShadowMapping` → `BerserkerCatSlab.SetShadowMapping`）；冷藍描邊是胸口高度以上的部分從爆炸點投到胸口平面的凸包（`CollectChestShadowPoints`）。
  - 墜月的月巡 8 → 5.2 秒（Dec 4 起沒有月巡，見下方「墜月演出改版」）（× 0.65，`patrolTime`；使用者選的「只縮月巡」，升月、定位、倒數不變）。
  - 背景驗收（試玩回饋 2）：F3 墜月照 T44 用 `BerserkerCatFinisher.DebugTrigger`，記每一段的時間；倒數開始時在每塊岩板的影子網格上暫時加 MeshCollider，8000 個地面點比「刀月 → 胸口被岩板擋住」與「刀月 → 地面點被影子網格擋住」（0 個不一致），描邊多邊形與判定 1 個不一致（凸包近似）。
- 試玩回饋 3（Dec 4，1.1.1；使用者決定）：
  - 出招預告改回 100%：`BerserkerCat.asset` 的 `telegraphScale` 1.1 → 1（欄位留著，F12「Boss」頁「預兆倍率」照樣能調）。
  - 普通格擋（藍）累積的失衡值降為 30%：`BerserkerCatData.blockImbalanceMultiplier`（0.3）乘在招式的 blockImbalance（或那一下帶的 `DamageInfo.imbalance`）上，例如格擋斜砍 10 → 3、上斬 20 → 6；盾反照舊是 blockImbalance × 1.75（不乘 0.3）。F12「Boss」頁「失衡規則（狂戰貓）」多一個「格擋倍率」。
  - 不要讓狂戰貓一直卡在斜砍與反手斬（斜砍 → 右後 → 反手斬 → 左上 → 斜砍 → …，原本左上只有斜砍一個候選）：`Stances.asset` 的無架式斜砍 × 0.5（近 50 → 25、中 40 → 20）、右後的反手斬 × 0.5（近 25 → 12.5、中 20 → 10），左上的近、中各加一個收刀／不派生（權重 25，斜砍 100 不變；連段第 2 招起照規則 +10）。使用者沒指定降多少，這是 Claude 選的：照權重表與選擇器的規則模擬（玩家一直在近或中距離），一次連段裡斜砍、反手斬連續 3 招以上的比例從 13–23% 降到 4–8%，每次連段平均招數從 2.5–3.2 降到 2.0–2.7；左上不加收刀時只降到 7–13%，加 50 時連段縮到 1.5–2.1 招。
  - 架刀之後必接下一刀（Dec 4 修，使用者回報「Boss 手舉起來、發出攻擊預告音效，卻沒有攻擊」）：左上加了收刀之後，架刀（抬刀扛肩、放刀前反光 `BerserkerGlint`，預告快速斜砍）結束時也會抽到收刀，看起來就是預告了卻不砍（背景自然打鬥約 240 秒 4 次）。`BerserkerCatMoveData.mustFollowUp`（`Guard.asset` 開著，BerserkerCatBuilder 的 InitGuard 也寫）讓選擇器在這招結束後的那一次抽選把 Hold（收刀／不派生）的權重設 0（Debug 面板寫「上一招之後必接下一刀」），出招或換架式就清掉；玩家在遠距離時照表先逼近。反手斬之後的左上照舊可以收刀。
  - 墊步（Dec 4，使用者決定）：玩家幾乎貼近（身體表面到玩家中心小於 `Stances.asset` 的 `sidestepGap` 0.9 m = 1 身位）時不再走路。選到踱步（或踱步中玩家貼上來）改成墊步 `Activity.Sidestepping`：繞著玩家往左或往右（隨機，出不了場地就換邊）`sidestepTime` 0.2 秒移 `sidestepDistance` 2.7 m（弧長；Dec 4 使用者要求從 1.35 翻倍。先快後慢、距離玩家不變、一直面向玩家），腳下塵土（`sidestepDust` = Fx_BerserkerDust）與腳步聲 `BossImpactKind.BerserkerSidestep`（佔位音 `Sidestep.wav`，不震）；墊完下一次抽選只出招（踱步、逼近、衝刺、緩步逼近、收刀／不派生的權重 0，Debug 寫「墊步之後出招」）。喘息總長不變（使用者決定），貼近時站著不走、面向玩家：站到喘息時間的 `sidestepStandRatio`（0.5）就墊步，剩下的時間是墊步的後搖（`Activity.SidestepPause`，站著面向玩家）再出招（使用者要求：降低墊步前搖、縮減的時間變成後搖）；離開 0.9 m 就照舊繞著走。
  - 後撤墊步（Dec 4，使用者決定）：第 `backstepMinPhase`（2）階段起墊步有 `backstepChance` 30% 改成直線遠離玩家 `backstepDistance` 2.7 m（`backstepTime` 0.25 秒、不出場地），墊完（含後搖）選擇器不經權重表直接出 `backstepMove` = 後撤劍氣（`Moves/Phase2/BackstepWave.asset`：`BerserkerCatBladeWaveData.fromHand`，瞬刃劍氣類別的拿刀版：不消失、不找場上的刀，預兆一開始朝玩家鎖定方向、擺握柄姿勢，白色長方形從身體表面往外 16.2 × 2.7 m，握柄 0.25 秒後劍氣 0.5 秒推到底，傷害 1.3 倍、中、可格擋可盾反、失衡 15，結束架式右後、計入連段、不套階段倍率）。BerserkerCatBuilder 只在不存在時建立並接到 `Stances.asset`。F12「架式（狂戰貓）」能調墊步與往後墊的值，招式頁有「後撤劍氣」。
  - 背景驗收（試玩回饋 3）：編輯模式直接對 Boss prefab 的失衡規則呼叫 `FromMoveHit`（格擋斜砍 3、盾反 17.5，上斬 6／35）；權重表的模擬是 `run_script` 跑的蒙地卡羅（每格 20000 次連段）；Play 模式自然打鬥 75 秒沒有錯誤、看得到「左上 —收刀→ 無」。

- 跳劈追擊（Dec 11，使用者決定，取代企劃書「上斬命中擊飛不接攻擊」）：上斬命中擊飛（直接命中或破防）後，上斬不留後搖，選擇器不經權重表、不看連段上限立刻出 `Moves/Phase1/LaunchChase.asset`（`BerserkerCatLaunchChaseMove`／`Data`；`BerserkerCatMoveData.followUpIfLaunched`，接了就取代 tauntIfLaunched 的理毛或收刀）。演出（使用者試看後改）：挑起 → 玩家在最高點滯空（上斬的 `launchHangTime` 0.5 秒，經 `DamageInfo.airHangTime` 給被打方，被別的攻擊打到就結束）→ Boss 起跳 0.45 秒每幀追到玩家後方 1.0 m、比玩家高 2.2 m（不拱弧線）→ 在上方停 0.15 秒舉刀 → 俯衝劈下 0.15 秒（0.06 秒開判定，判定套在玩家身上，14.4 = 跳斬的一半，不可格擋、不可盾反、不理受擊後無敵；翻滾無敵與 F2 照常）→ 0.3 秒落回地面（強烈震動、裂痕、煙塵）→ 後搖 0.5，結束架式落地。不套階段倍率、預兆倍率與簡單模式加值；不計入連段、不累積失衡。玩家的反應是新的 `HitReaction.Slam`（擊落，往後加）：在空中時往下砸（PlayerStats `slamFallSpeed` 14、推開 `slamPushDistance` 0.6）落地倒地，在地上等於大。背景驗收：上斬命中擊飛 → 玩家約 0.45 秒到 2.8 m 停住 → Boss 升到約 5 m → 命中後約 0.8 秒劈中、0.18 秒砸回地面倒地；F2 時上斬閃過、不追擊。F12 招式頁與「刀盾狗」頁能調。
- 試玩回饋 4（Dec 18，朋友試玩；使用者決定照建議全改）：
  - 格擋（所有 Boss）：盾反判定 0.15 → 0.25 秒；格擋不直接扣血（Dec 22 起變成內傷，見「內傷與設定頁」）；破防硬直 1 → 1.5 秒。連按懲罰：這次舉盾跟上一次舉盾的間隔短於 `parrySpamInterval` 0.4 秒就累計一次，盾反判定 × `parrySpamFactor` 0.6 的次數次方（`PlayerController.ParryWindowScale`），盾反成功或間隔夠長歸零。
  - 格擋後判定（使用者提的）：沒舉盾、正面被可格擋的攻擊直接打中後 `lateBlockWindow` 0.12 秒內按舉盾，那一下改算格擋。可以後判定的直接命中先不扣血，窗口過了才扣（使用者決定：不要先扣再退血；`PlayerHealth.Update` → `CommitLateBlock`，下一下攻擊結算前也會先扣；致命的一下也是窗口過了才倒下；OnDamageTaken 回報的 lost 是預定要扣的量）。`PlayerHealth.TryLateBlock`（PlayerController 在按下舉盾那一幀呼叫）改成格擋的內傷與耐力消耗（會破防就不改、馬上照被打中扣血）、清受擊後無敵，送 `OnLateBlock`；PlayerController 取消受擊反應改成格擋的推開，PlayerFeedback 播格擋的藍圈與聲音。只給站在地上、反應是沒指定／小／中／大的：擊飛、極大、壓制、擊落會讓攻擊方接後續（跳劈追擊、連抓），不倒回。攻擊方收到的仍是 Hit（失衡值、上斬被擋這類派生不重算）。
  - 倒地無敵：倒地（推開、躺著）到起身開始後 `getUpInvulnerableTime` 0.5 秒無敵（`PlayerController.IsInvulnerable`），取代 T38「倒地不另外無敵」。
  - 刀盾狗的刀：輕攻擊 reach 1.8 → 2.4、重擊 2.0 → 2.6（刀盾狗與測試狗）。
  - 狂戰貓：預兆倍率 `telegraphScale` 1.0 → 1.3；墊步 `sidestepTime` 0.2 → 0.35 秒（距離 2.7 不變）；怒吼範圍 5.4 → 3.6 m；擲刃出手時地上的白色路線就淡出（原本留到刀插地）。
  - OIIA 貓的龍捲風：持續 5 → 3 秒、追速 4 → 3 m/s。
  - 音量：`sfx.boss.telegraph_unblockable` 0.75 → 0.45、`sfx.berserker_cat.hiss` 0.8 → 0.55。
  - F12「刀盾狗」頁多盾反判定、連按間隔與倍率、後判定、格擋減傷、破防硬直、倒地無敵。
  - 背景驗收（Dec 18）：`run_script` 掛驅動（巢狀 IEnumerator 要用堆疊展開，否則 `yield return WaitTime(...)` 不會等），停掉 BossController 後直接對 PlayerHealth `TakeDamage` 再呼叫 `TryLateBlock`（Unity 不在前景時先設 `Application.runInBackground = true`，否則 Play 模式時間不走；Play 中重新編譯會讓場景物件壞掉，先停 Play 再編譯）；舉盾用反射設 `IsBlocking`／`blockStartTime`，連按用反射設 `parrySpamCount`。
- 背景驗收注意（Dec 11）：Unity 讀到的存檔資料夾是舊的快照（只有 `save_editor_slot2.json`、`save_slot1.json`），但寫檔會寫進真的資料夾。進 Play 前用 shell 對真的資料夾算 md5，結束前用反射把 `ProfileStore.data` 設成 null（離開 Play 時就不會寫回欄位），結束後再比對 md5。

## 熔岩山頂場景（Dec 3，使用者決定）

- 規格（使用者決定）：狂戰貓場景換成有熔岩裂痕的黑紅色山頂，外圍沒有空氣牆而是懸崖，天氣是雷雨，遠處天空不時閃電；掉進虛空扣最大血量的 25%，過程中鏡頭停在懸崖上方看著玩家消失，然後把玩家傳送回離邊緣一段距離的地方。扣到 0 就摔死，鏡頭照樣停在懸崖上方、接一般的戰敗畫面（菜）。Boss 在玩家掉下去時照常行動。入口是南側伸出的一塊岩台（出生點與登場不變）。墜月期間閃電照常打，只是暗一點。
- `Editor/BerserkerCatSceneryBuilder`（Tools > Berserker Cat > Build Scenery；Build Arena 最後也會跑）照 `ScriptableObjects/Boss/BerserkerCat/Scenery.asset`（`Core/LavaSummitData`，全是視覺參數）原地重建：拿掉序章的 `Level`（森林、草叢、遠山、隱形牆）與 `AfternoonVolume`，重建 `Level`、`StormVolume`、`Weather`、`VoidFall`。網格在 `Models/BerserkerCatArena/Meshes`（每次 `Clear()` 重填），材質與天空在 `Models/BerserkerCatArena/Materials`（岩石、熔岩、天空的顏色每次照資產寫回）。
  - `Level/Ground`：y = 0 的平地（MeshCollider 就是這張網格，Default 層），邊緣半徑 17.4 ± 0.6 m（一定大於場地半徑 16.2），南側 180° 的岩台伸到 21 m。佈景只有地面有碰撞；懸崖、岩柱、遠山、雲海都沒有。
  - 懸崖往下一圈圈內縮（上寬下窄），下面是虛空與雲海（y −24，山腳下被映紅）。
  - 懸崖外的岩石（Dec 23，使用者決定換成正式模型）：玄武岩柱叢 `SM_Basalt_A..C` 與外圈彎向場地的大岩刺 `SM_LavaSpire_A..C`（`Art/Blender/assets/env/SM_LavaRock.py`），數量、縮放、距離在 `LavaSummitData`。三條距離規則：表面離懸崖邊緣至少 `rockEdgeGap` 1.8 m（掉下去的玩家從這個空隙落下，目送的鏡頭才不會被擋住）；離邊緣不到 `cameraClearance` 5.5 m 的岩柱叢頂端壓到 `nearRockTop` 0.5 m 以下（玩家背對懸崖時鏡頭會退到那裡）；岩刺在 11 m 以外，而且不投影子（影子會橫過場地蓋住地面預兆）。模型的 `_Glow` 部件由 Builder 換成 `Lava_Rock` 材質，自己一個 GlowPulse，墜月時跟著熄掉。
  - 破碎神殿（Dec 23，使用者決定，`Level/Temple`，模型 `Art/Blender/assets/env/SM_Temple.py`）：場內只有貼地的碎石板 `SM_TempleFloor`（高 5 cm 以內、沒有碰撞，中央刻彎月，岩台有石板路）；外圍是斷柱殘段 `SM_TempleColonnade_A..C` 與正對入口的巨貓石像 `SM_TempleStatue`；懸崖邊有低矮碎塊 `SM_TempleRuin_A..B`（跟岩柱叢同一套距離規則）。**不能擋到墜月**（使用者要求）：鏡頭在墜月時會退到離中心約 29 m，高的東西一律放在 `templeRadius`、`statueRadius`（30 m 以上），岩刺再往外；都不投影子、沒有碰撞。
  - 碑文（Dec 23，使用者決定用「拉米精靈體」，注音拼成的方塊字）：石像台座刻「月墜之時／躲進石影」（墜月的攻略），斷柱 A、B 各四句、C 兩句，部件是 `<名稱>_Text<n>`（石板與刻痕）與 `<名稱>_Text<n>_Glow`（透出熔岩光的字，墜月時跟著熄掉），`KeepVerse` 讓每組斷柱只留一句、同一種輪流用。句子與每個字的破損在 `SM_Temple.py` 的 `VERSES`／`STATUE_VERSE`；要用新的字時先把字形外框補進 `Art/Blender/assets/env/lami_elf/glyphs.json`。**字型檔（TTF）不放進專案**：授權允許轉檔、嵌入遊戲，但不能另外上傳分享字型，授權文件跟外框放在一起。貼在表面的平面字匯出時 `make_object`、`finalize` 都要 `recalc=False`，不然會隨機翻面。
  - 熔岩裂痕畫在石板上面（離地 5 cm）。懸崖邊的熔岩瀑布沿用崖壁自己的三角形往外推，不會跟崖壁穿插；遠景是火山 `SM_Volcano_A..B`，只有 `glowingPeaks` 座有熔岩。墜月時地上的裂痕、瀑布、岩石、神殿與火山的發光（各自的 GlowPulse）都會熄掉。
  - 狂戰貓的補光 `Level/BossLights`（Dec 23）：兩盞方向光，只照渲染層 `ArtTools.BossLightLayer`（6，跟大樹守衛同一層；BerserkerCatBuilder 替狂戰貓的 Renderer 開這一層，刀月與岩板不算），不照地面與玩家，墜月時由 BerserkerCatFinisherStage 跟主光一起變暗。顏色、亮度、角度在 `LavaSummitData`。
  - 熔岩裂痕與懸崖面的熔岩紋是 Unlit 的 HDR 顏色（Bloom 發光），`Core/GlowPulse` 用 MaterialPropertyBlock 慢慢脈動；純視覺，沒有傷害。火星粒子從山頂往上飄。
  - 天色：主光（原地更新；墜月的 BerserkerCatFinisherStage 引用它，WireFinisherScene 讀 `RenderSettings.sun`）、漸層天空 `Sky_BerserkerStorm`、Trilight 環境光、指數平方霧、`StormVolume`（優先度 1：Bloom、對比、暗角、曝光補償 `LavaSummitData.postExposure`）。Dec 3 試看後整體調亮一點：主光 0.55 → 0.75、環境光約 ×1.2、曝光 +0.3 EV（太暗或太亮先調這三個，再跑 Build Scenery）。
- 雷雨（`Weather`）：雨是世界空間的粒子，`Core/FollowPosition` 讓雨區跟著主鏡頭；雨聲是 AudioManager 底下的 `Ambient_Rain`（循環、2D，Dec 9 起由 SoundLoop 播 `amb.lava_summit.rain`），登記在 `AudioManager.ambientSources`，吃音效音量。遠處的閃電 `Core/StormLightning`（數值在 `Weather.asset` 的 `StormWeatherData`）：每 6–15 秒在 70–110 m 外的天空劈一道鋸齒閃電柱（三條 LineRenderer 輪流當主幹與分岔），閃光燈（不投影子的方向光，平常強度 0）亮一兩下，0.9–2.2 秒後打雷（2D，`sfx.weather.thunder`，三種滾雷）。跟著遊戲時間，暫停時停住。墜月期間 `BerserkerCatFinisherStage` 呼叫 `SetDimmed`（升月變暗、力竭或中止恢復，亮度 × `finisherScale` 0.4）。
- 掉進虛空（`Battle/VoidFallHandler`，IPlayerBinding，數值在 `VoidFall.asset`）：
  - 玩家腳底比山頂地面低 `fallDepth` 2 m 就算掉下去 → 鎖住玩家與鏡頭輸入，`CameraController.BeginWatch` 讓兩台鏡頭不再跟著玩家，0.35 秒內移到最後站著的地方往外 1 m、高 5 m 停住，只轉頭看著玩家（從邊緣外面往下看，才不會被山頂擋住）。
  - 目送 `watchTime` 1.2 秒後扣最大血量的 25%：`PlayerHealth.TakeEnvironmentDamage`（不經格擋、翻滾與受擊後無敵；F2 強制無敵照樣擋）。
  - 沒死：`SceneFlow.FadeTo` 黑幕（0.2 秒）→ 全黑時傳送到最後站著的地方往場地中心退 `respawnInset` 3 m、面向中心 → `EndWatch`、自由視角擺到玩家背後 → `PlayerHealth.GrantInvulnerability` 1 秒 → 淡入 0.3 秒。
  - 扣到 0（或被打死後身體飛出懸崖）：`HoldWatch` 讓鏡頭停在懸崖上方，戰敗畫面照 BattleManager 的流程出現。
  - 暫停時跟著停；BattleManager 在暫停解除時解鎖玩家，VoidFallHandler（`[DefaultExecutionOrder(100)]`）在目送中再鎖回去。
- Boss 的實心碰撞推不下懸崖：Boss 中心最多到 14.45 m（`bossWallClearance` 1），身體表面約 15.5 m，邊緣至少 16.8 m。被招式打退（大 2.7 m、極大 3.6 m）或自己翻滾出去就會掉下去，這是新場景的玩法。
- 墜月的調整（Dec 3，使用者決定）：
  - 大招時更暗：`BerserkerCatFinisherStage` 的暗值改成主光 0.04、環境光 (0.03, 0.012, 0.018)、霧 (0.05, 0.012, 0.018)、曝光 −0.9、暗角 0.45（Builder 每次重建這個物件，數值是程式裡的預設值）。
  - 地面的熔岩痕跡消失：轉暗時熔岩（山頂裂痕與懸崖熔岩紋）照進度壓到黑、全熄時 renderer 關掉，火星停噴；恢復時亮回來。接線在 `BerserkerCatSceneryBuilder.WireScene`（Lava 的 GlowPulse → 墜月轉暗的 `lava`、火星 → GlowPulse 的 `particles`）。
  - 岩板高度改回 4.65 m（`Moonfall.asset` 的 `slabHeight`；Dec 4 起 2.5 m，見下方「墜月演出改版」）。
  - 墜月劈下時岩板炸碎（Dec 4 起是衝擊波碰到才炸；`BerserkerCatSlab.Explode`，取代沉回地下；Boss 倒下中止墜月時照舊 `Crumble`）：岩板瞬間消失、碰撞關掉；火光 `Fx_BerserkerBlast`（HazardBuilder.BuildBerserkerFx，加算的球往外脹，帶點光源）、火花（岩板底下的 `Sparks` 粒子）、黑煙（`Fx_BerserkerDust` 染黑）、地裂紅光；每塊 16 個碎石（`Debris/Chunk*`，網格是石碑的碎塊）往外往上飛，受重力落下、在地上彈一下（往下打射線找 Default 層，懸崖外就一直掉），1.6–2.4 秒內縮小消失。碎石沒有碰撞與判定，數值是 BerserkerCatSlab 的視覺欄位。爆炸聲是 `SlabBreak.wav`（重新合成，GUID 不變），`berserkerSlabBreak` 的震動 0.15 → 0.45。
- 狂戰貓場景沒有外牆，`ArenaWall` 層沒有物件；鏡頭的 Deoccluder 照舊只撞 Default 與 ArenaWall（佈景沒有碰撞，不會擋鏡頭）。
- 接線：`BerserkerCatSceneryBuilder.WireScene` 接閃電 → 墜月轉暗、掉落 → 場地中心／鏡頭／SceneFlow／GamePause、雨 → Main Camera、雨聲 → AudioManager，最後重跑 `PlayerSpawnerBuilder.Wire`；`BerserkerCatBuilder.BuildInScene` 結尾也會跑（只重建 Boss 時接回重建的墜月轉暗），場景裡還沒有熔岩山頂時什麼都不做。
- 背景驗收（Dec 3）：Play 模式先用 eval 進（進 Play 會重載 domain，在那之前掛的驅動會消失），等 `Time.time` 開始走再用 `unity command run_script` 掛驅動。等登場結束、把 BossController 關掉，`PlayerController.Teleport` 到北邊邊緣內 15.5 m 再用 `CharacterController.Move` 往外走；讀 `VoidFallHandler.Current`／`LastGround`／`LastRespawn`、Main Camera 的位置與朝向、`PlayerHealth.Current`／`IsHitInvulnerable`；閃電用 `StormLightning.StrikeNow`，讀閃光燈強度與 LineRenderer；墜月變暗用 `BerserkerCatFinisher.DebugTrigger` 再讀 StormLightning 的 `scale`；截圖用 Main Camera 暫時 `targetTexture` + `Render`。測前備份 `save*.json` 與 LastSlot、DeveloperMode，測完還原。

## 獎勵、技能樹改版、投擲物與靶場（Dec 4，使用者決定）

- 改版（`ThrowableBuilder.ApplyRework`，刀盾狗的樹還沒有 `throwable` 節點時做一次，之後在資產調）：刀盾狗的技能樹只剩一格「投擲物」（1 點，`SkillNode.unlocksSlots` 解鎖投擲物欄）；OIIA 貓首通獎勵只剩「解鎖被捕捉的 OIIA」；任務「轉暈那隻小笨貓！」只給技能點 ×1。厚皮項圈與反擊護符保留但不發（使用者決定：留在 GameDatabase，舊存檔照樣能穿，來源提示「目前沒有取得方式」）。舊存檔學過的已刪節點不算，在營火重置會退回 `spent`。
- 欄位解鎖：`SkillNode.unlocksSlots` 列出的欄位種類，角色學會那個節點才有（`EquipmentLoadout.IsSlotAvailable`／`SlotUnlockNode`／`LockedSlotNodeFor`）。沒有的欄位鐵匠鋪不列、穿不上；要那一格的裝備下方寫 `HubUIData.slotLockedFormat`（「在營火學會技能「投擲物」後才有投擲物欄。」）。`PlayerSpawner.ReapplySkills` 也重新登記裝備，重置技能後投擲物跟著卸掉。刀盾狗的 `equipmentSlots` 是 項圈、護符、投擲物。
- 技能說明的按鍵：說明裡的 `{動作名}`（例如 `{Throw}`）由 CampfireUI 換成 `Player/<動作名>` 目前裝置的鍵（`BindingText.ReplaceActionTokens`，換裝置時重畫）。
- 投擲物（`Player/Throw`：Q、手把 RT，在改鍵清單裡）：
  - 裝備 `EquipmentData` 的效果 `ThrowableEffect` 把 `ThrowableData` 交給角色身上的 `Player/PlayerThrow`（owner token：重新套用數值時同一種保留次數與冷卻）。PlayerController 在站著、沒有其他動作、`CanBegin` 時開始 `PlayerAction.Throw`（往後加）：`releaseTime` 放手生成 `Hazards/ThrownProjectile`，放手前被打斷退回次數；放手後可以舉盾取消。
  - 飛行：朝面向水平直飛，自轉繞飛行方向（OIIA 的自轉梗）。Hitbox（球）掃 Hurtbox；往前 SphereCast（Default、ArenaWall）撞到不能打的東西 → 消失；撞到的實心碰撞屬於 IDamageable（Boss 本體、靶）時停下讓 Hitbox 結算；超過 `maxDistance` 也消失。消失一律是爆炸（使用者決定：原本撞牆、飛遠是白煙，已刪），只有打到結果不是 Ignored（含無敵的 Evaded）才有傷害；特效與音效由 PlayerThrow 播（`Fx_BerserkerBlast`，佔位音借狂戰貓的 Throw／SlabBreak）。
  - 傷害：`DamageInfo(40, 不可格擋, 不可盾反, 輕攻擊第 1 段失衡 × imbalanceStrikes)`＋`WithFlinch(flinchTime, imbalanceStrikes)`。`DamageInfo.flinchTime`／`strikes` 是新欄位（預設 0／1）；狂戰貓的失衡規則把懲罰窗口加值 × `strikes`。
  - 硬直（使用者決定：打斷招式）：BossController 訂閱 BossHealth.OnDamaged，結果 Hit 且 `flinchTime > 0` 時 `Flinch`：打斷目前的招、`BossState.Flinched`（往後加）計時後回 Idle。轉階段、待轉階段、頭暈、倒下、CombatSuspended、進場招式（大迴旋）與 Finisher（墜月）不硬直；已經在硬直就延長到較長的那個。狂戰貓的選擇器在硬直時結束連段、收回場上的刀、回到無。BossDamageFeedback 的後仰 × `flinchHitScale`。無敵（萬根齊發、墜月）時只爆炸、不硬直。
  - 次數只活在角色身上：每次換場景重新生成就補滿（每場 3 次）；休息區的 PlayerSpawner `refillThrowables` 開著（HubBuilder 設定，Tools > Hub > Wire Throwable Refill），丟完 `refillDelay` 10 秒補滿。
  - HUD：`UI/ThrowableHudUI`（自己一個 Canvas `ThrowableHud`，玩家 HUD 上方 (48, 186)）：圖示、冷卻遮罩與秒數、按鍵、剩餘次數圓點、休息區補滿倒數；沒裝、輸入鎖住（`PlayerController.OnInputLockChanged`，新事件）或倒下時藏起來。Boss 戰、序章、休息區都有（PlayerSpawnerBuilder.Wire 自動補）。
  - 飛行物件 `Prefabs/Throwables/CapturedOiia.prefab`：OIIA 貓的模型定格在飛撲的姿勢、漩渦眼（拿掉碰撞與腳本、關著的子物件刪掉），大小固定在 `ModelUnit`、不跟著 Boss 變，臉朝飛行方向、中心在轉軸上。重建 OIIA 貓後要再跑 Build Throwables。
- 靶場（休息區，傳送門與鐵匠鋪中間的空地 x 5–15、z 1 到 −9）：`HubLayoutData.rangeTargets`（稻草人 SM_Scarecrow ×2、箭靶 SM_Target ×2，面向西）與 `rangeProps`（稻草捆 SM_HayBale_A／B、柵欄 SM_Fence、燈籠柱 SM_Lantern ×3），模型在 `Art/Blender/assets/hub/SM_HubRange.py`。HubSceneryBuilder 建在 `Level/Scenery/Range`（靶）與 `Village`（裝飾）：都加包住模型的實心碰撞；靶另有子物件 Hurtbox（Hurtbox 層的觸發膠囊）與 `Hub/RangeTarget`（IDamageable，回傳 Hit、跳傷害數字、往遠離攻擊的方向晃，投擲物晃得比較大；不扣血、不會壞，不標 Static）；燈籠柱在燈籠中心加不投影子的點光源（`HubLayoutData.lanternCenter`／`lanternLight*`）。標題畫面的佈景複本拿掉 Hurtbox、RangeTarget 與 LockOnTarget。靶可以被鎖定（使用者決定）：靶的根物件掛 LockOnTarget，看的點與標記是模型底下的 `LockAim`（模型中心、跟著晃），俯角與框取半徑在 `HubLayoutData.rangeLockPitch`／`rangeLockFramingRadius`；休息區的 HubUI Canvas 有跟 Boss 戰同一個鎖定標記（`BattleUIBuilder.BuildLockMarker`，Build Hub UI 建）。HubSceneryBuilder 找 HubBuilder 的 `Stations` 時排除佈景底下同名的分組（原本會拿到等一下就被刪掉的那個）。
- 背景驗收（Dec 4）：用沒用到的欄位 4 建測試存檔（`StartNewProfile(3)`、MarkStoryIntroSeen、反射設 `prologueDone`、UnlockEquipment、AddSkillPoints），休息區反射呼叫 `HubManager.Open` 打開營火學 `Campfire.Learn`、打開鐵匠鋪 `Blacksmith.Toggle`，丟用反射呼叫 PlayerController 的 `StartThrow`（直接按 Q 在背景送不進 Action）；Boss 戰先 `CutsceneDirector.Skip`、設 `ForcedInvulnerable`，等 Boss 進預兆或出招時把玩家擺在 Boss 往場地中心那一側 7 m（擺在場外會掉下去）再丟，讀 BossHealth、BossStagger、BossController.State；序章先把 `SkipPrologue` 設 0、`PrologueCutsceneFlow.DebugSkipEntrance` 開戰。測完 `DeleteSlot(3)`、還原 LastSlot、DeveloperMode、SkipPrologue。

## 營火的拍照模式（Dec 4，使用者決定）

- 規格（使用者決定）：刀盾狗坐在營火時，畫面右下角出現「拍照模式」按鈕與按鍵圖示（T），按了進入拍照模式；按鍵不進設定、不能改。手把配置與 WASD 的意思是 Claude 提的、使用者確認的。
- 按鍵（`InputSystem_Actions` 的 `PhotoMode` map）：

  | 功能 | 鍵鼠 | 手把 |
  | --- | --- | --- |
  | 進入（坐在營火時） | T | View |
  | 離開 | Esc | B、Start |
  | 啟用／停止相機移動（Dec 4 使用者加的；進入時是停止） | R | A |
  | 顯示／隱藏按鍵說明 | E | Y |
  | 顯示／隱藏村長 | F | X |
  | 預設角度 1／2 | 1／2 | LB／RB |
  | 移動（沿鏡頭的水平方向：W/S 前後、A/D 左右；這一列以下要先啟用相機移動） | WASD | 左搖桿 |
  | 下降／上升 | Ctrl／Space | LT／RT |
  | 轉動視角 | 滑鼠移動 | 右搖桿 |
  | 放大／縮小（改視野角度） | 滑鼠滾輪 | 十字鍵 ↑↓ |

- `Hub/PhotoMode`（營火底下的 `PhotoMode` 物件，PhotoModeBuilder 建）：`Campfire.Seated`（走到站位點坐好）而且沒暫停時 `Available`；進入時拍照鏡頭 `PhotoCamera`（CinemachineCamera，平常優先度 0）擺到預設角度 1 並把優先度調到 `PhotoModeData.cameraPriority`（30）。預設角度 1 = 營火站點鏡頭，預設角度 2 = 標題畫面的角度（站點鏡頭再照 `angle2LocalOffset`／`angle2Yaw`／`angle2Pitch` 位移、轉向；數值抄自 TitleLayoutData，Hub 不能引用 Title，兩邊各自調）。鏡頭收在站位點水平 `maxDistance` 8 m、高 `minHeight` 0.25–`maxHeight` 5 m 內，視野 15–80°。離開時鏡頭混回站點鏡頭、村長出現、按鍵說明下次進入時重新顯示。
- 相機移動（`PhotoMode.CameraEnabled`，R／A 切換）：進入拍照模式時是停止，停止時移動、升降、轉動、放大縮小都不理；預設角度、隱藏村長、隱藏說明、離開照樣能用。按鍵說明裡要先啟用的四列（`PhotoHint.needsCamera`）在停止時變淡（`photoHintDisabledAlpha`），R／A 那一列啟用時改成「停止相機移動」（`cameraOnLabel`）。
- 營火介面一直開著（`HubManager.Current` 是營火），所以玩家與自由視角照樣被鎖住、ESC 選單不開；相機移動啟用時 HubManager 不放開游標（滑鼠轉視角），停止時游標放開。Esc／B 在拍照模式只負責離開：CampfireUI 在離開的那一幀（`PhotoMode.ExitFrame`）不把同一顆返回鍵當成關營火。
- 介面（`UI/PhotoModeUI`，HubUI Canvas 底下的 `PhotoMode`，HubUIBuilder 建）：右下角的按鈕（滑鼠點也能進入，不參與鍵盤、手把導覽）左邊的按鍵圖示讀 `PhotoMode/Enter` 目前裝置的鍵（T／View）；左上角的按鍵說明照 `HubUIData.photoHints` 依 InputHintDevice 換鍵鼠或手把的字。進入時 CampfireUI 藏起面板並取消選取（手把 A 不會按到看不見的按鈕），離開時照原本的頁面顯示回來。站點開著時互動提示、村長頭上的標記、投擲物 HUD 本來就藏著，所以按 E 藏起按鍵說明後畫面沒有任何 UI。
- 隱藏村長：`VillageChief.SetModelHidden` 只關底下開著的 Renderer 與提燈的光，碰撞與對話不動，離開拍照模式時開回來。
- 背景驗收（Dec 4）：用 `InputSystem.AddDevice<Gamepad>` 的虛擬手把送 `QueueStateEvent`（手把不受 Game 視窗焦點限制；鍵盤、滑鼠在背景送不進 Action，要在前景試），打開營火用反射呼叫 HubManager 的 `Open`；讀 `PhotoMode` 的 `CameraPosition`／`Yaw`／`Pitch`／`FieldOfView`，畫面用 `ScreenCapture.CaptureScreenshot`（含 Overlay UI）。

## 墜月演出改版（Dec 4 使用者決定，Dec 25 演出與節奏重做）

- 規格（Dec 4 使用者決定，Dec 25 沒有動）：岩板 2.5 m 高、影子從岩板延伸到場地邊緣；月亮在場地中央上空膨脹到場地直徑的一半，墜到約玩家跳起的高度縮成亮點再爆炸；衝擊波碰到的岩板炸碎，岩板後面的玩家被推到場地邊緣（不扣血、倒地），沒躲的灰飛煙滅；爆炸後狂戰貓才落地暈眩；膨脹期間照樣潛伏撲擊；「月落」與從第二階段重試保留。
- 流程（`BerserkerCatMoonfallMove`，`Stage`：Rise → Grow → Silence → Leap → Pose → Cut → Drop → Point → Blast → Fall → Slam；數值在 `Moonfall.asset`）：
  - 升月 Rise（`telegraphTime` 2.2）：蓄力 `gatherTime` 0.55 → 擲刀（`Throw` cue，這時就放掉鎖定）→ `climbTime` 0.9 飛到中央上空 → 綻開成月亮（`MoonRise` cue：場地瞬間轉暗、音樂停）。
  - 膨脹 Grow（`growTime` 6.5）：分三拍，每拍結尾鐘響（前兩聲 `Bell` cue，第三聲就是 `Leap` cue）、月亮跳大一截（`beatDiameters`）、多亮一組裂痕與一段符文環、月光與天色再紅一級、心跳更快。時間 = max(`growTime`, 全場跑到最近影子的最長秒數 + `reactionTime` 0.5)，最多 `maxGrowTime` 12，再加簡單模式的 `moonfallCountdownBonus`。
  - 安靜 `silenceTime` 0.25 → 躍到月前 `leapTime` 0.45（停在「玩家背後的鏡頭 → 月面」的線上，剪影才會襯在月面）→ 舉刀 `poseTime` 0.4 → 斬月（`Cut` cue）`cutTime` 0.25。
  - 墜落 `dropTime` 0.5（外殼炸開、白熱的核心落下）→ 亮點 0.15（`Judged` cue，慢動作只在這裡）→ 爆炸（`Strike` cue：恢復全速、判定一次）→ 衝擊波 `ringTime` 0.6 → `blastHoldTime` 0.35 → 摔下來（`Fall` cue：場地開始恢復）`fallTime` 0.7 → `slamTime` 0.3 → 力竭。
  - 躲過的結算：傷害 0、`ignoreDefense`＋`ignoreInvulnerability`、`pushDistance` 推到離場地邊緣 `survivorEdgeMargin` 0.7 m、反應 `survivorReaction`；沒躲過：`lethalDamage` 9999 加 `DamageInfo.disintegrate`。
- 外觀分工（都掛在刀月節點底下，**視覺參數在各元件上，重建 prefab 會蓋回程式裡的預設值**）：
  - `BerserkerCatMoon`：血月模型 `SM_BloodMoon`（外殼 18 片、裂痕 3 組、核心、符文環 3 段；第三組裂痕裡有貓眼）、月光、判定。材質用 `Assets/Shaders/MoonShell.shader`：不吃場景的光與霧。裂痕後一組蓋在前一組上面，沒亮的要關掉 Renderer。
  - `BerserkerCatMoonSky`（雲渦、螺旋、漣漪、拖尾、撕開的天空）、`BerserkerCatMoonBlast`（刀痕、吸入、爆炸、衝擊波、焦痕）：各有自己的 Builder（`BerserkerCatMoonSkyBuilder`／`BerserkerCatMoonBlastBuilder`）與 `Assets/Art/Shaders/MoonSky*`、`MoonBlast*`；每幀的 `Follow`、`SetRing`、`SetCutRadius` 由招式呼叫。
  - 岩板是三塊神殿石碑 `SM_MoonStele_A..C`（碑文「躲進石影」「石影守人」「避月」）。碰撞、影子判定、投影子都用簡化的外殼 `_Hull`，**改模型時外殼要一起改**。碑文與背後的冷藍小燈在玩家躲進那一塊的影子時變亮。碰撞在 Ignore Raycast 層：擋人、不擋鏡頭。
- 鏡頭（`BerserkerCatCameraCues`，數值在 `BerserkerCatCamera.asset`）：擲刀到力竭期間 `CameraController.SetFocus` 讓自由視角自己轉到玩家背後、面向場地中央（玩家轉視角就讓開，停手 `focusIdleDelay` 秒再接著轉；離中央 `focusNear` 以內不轉）。原因：Boss 隱身後鎖定消失，鏡頭會留在舊方向，月亮與爆炸都在畫面外。`CameraFraming` 多了視野（fov）。三裂不用平常跳斬的上仰（會對著黑天空），改用 crack 一組拉遠。
- 月亮的高度：`moonHeight` 18 是長到最大時的中心，小的時候下緣停在同一個高度；不抬頭要看得到月亮的眼睛，也不能低到像 9.5 m 那樣（使用者覺得太低）。投影子的月光固定在 `lightHeight` 21 m，跟月亮分開。
- 影子：光源是爆炸點（`BlastPoint`），不是天上的月亮。判定 = 爆炸點到玩家胸口的線段被岩板擋住（`ShadowedAt`）；影子網格每一點的高度換成 min(L(y − c)/(Hb − c), 0.92·L)（L 月光高、Hb 爆炸點高、c 胸口高；`ShadowMapping`），地上的影子剛好是判定的範圍。
- 倒數的鐘聲是 `sfx.berserker_cat.moon_toll`，不是刀柄鈴鐺（鈴鐺預設關掉，倒數會沒有聲音）。每聲鐘前 2.1 秒播 `moon_swell`，長度要跟 `swellLead` 一致。
- 灰飛煙滅：`DamageInfo.disintegrate`（`WithDisintegrate`）的攻擊打死玩家時，PlayerFeedback 放 `Fx_Ash`（HazardBuilder.BuildAsh，灰燼與火星往上飄，CombatFeedbackBuilder 接到角色 prefab 的 `ashPrefab`），`vanishDelay` 0.12 秒後 `DaoDunDogAnimator.SetVanished` 關掉角色所有的 Renderer。月落：`BattleSettings.moonfallFreezeTime` 改成 0（不定格），`moonfallResultDelay` 2 秒後出「月落」戰敗畫面；從第二階段重試照舊。
- F12 招式頁「[2] 墜月」與 Boss 頁的鏡頭重點能調；Debug 面板顯示膨脹時間與衝擊波半徑。`Moonfall.asset` 裡有幾個舊鍵沒用到。
- 背景驗收（Dec 4）：F3 用 `BerserkerCatFinisher.DebugTrigger`，膨脹開始時用 `ShadowedAt` 找一個岩板後面的影子點（或空地）`Teleport` 過去；躲在影子裡的推到 15.5 m、倒地、血量不變，Boss 落地後暈眩；空地上的灰飛煙滅（角色的 Renderer 全關、有 `Fx_Ash`）、2 秒後戰敗。岩板後面的影子量到半徑約 16.1–16.2 m（場地邊緣）。截圖時玩家要面向場地中央：背對時鏡頭在爆炸點旁邊，整個畫面會被爆炸蓋白。

## 功能引導（Dec 11，使用者決定）

- 規格（使用者決定）：完成村長的第一個任務（「轉暈那隻小笨貓！」）後，地上的光點路徑帶玩家去營火；營火的「技能樹」頁籤與「投擲物」節點右上角各一個黃色「!」，點一次就消失；節點的「!」點過、離開營火後路徑改帶去鐵匠鋪，鐵匠鋪的「被捕捉的 OIIA」也有黃色「!」（引導期間取代「新」）。路徑整個存檔只出現一次：玩家忽視引導離開休息區（例如直接去打 Boss），下次回來不再出現；黃色「!」留到點過為止（存在存檔）。
- 流程在 `Hub/HubGuide`（數值在 `ScriptableObjects/Hub/HubGuide.asset`，`Hub/HubGuideData`）：VillageChief 回報任務時送 `OnQuestTurnedIn`，是 `triggerQuest` 就 `ProfileStore.BeginGuide`（記下 `guideId`、加上三個「!」，已經開始過就不做事），路徑目標設成營火。目標換到鐵匠鋪是在營火關掉時（`HubManager.OnStationClosed`）而且節點的「!」已經不在；打開鐵匠鋪時路徑結束。路徑的狀態只活在這次進休息區，不存檔。舊存檔（已經回報過任務）不會補播。
- 「!」的 id：`HubGuide.SkillTreeTabBadge`（`campfire.skill_tree_tab`）、`SkillNodeBadge(節點 id)`（`skill.throwable`）、`EquipmentBadge(裝備 id)`（`equipment.captured_oiia`；沒解鎖那件裝備時不加）。HubGuide 在 Start 與變動時送 `OnBadgesChanged`；CampfireUI（頁籤、節點）與 BlacksmithUI（裝備格）訂閱，按鈕被點了（onClick：滑鼠點或手把 A，導覽經過不算）呼叫 `HubGuide.Acknowledge` 拿掉並存檔。鐵匠鋪那一格有「!」時不顯示「新」，「!」點掉後「新」照原本的規則（關掉鐵匠鋪時清掉）。新的「!」照這個做法：在 HubGuideData／HubGuide 加 id，介面樣板加 `GuideBadge`。
- 光點路徑（`Hub/GuideTrail`，IPlayerBinding）：一個不發射的 ParticleSystem，每幀 `SetParticles` 從玩家腳下直線排到目標的站位點（不避開障礙物），HorizontalBillboard 平躺、往目標流動、兩端淡入淡出；站點介面開著、玩家已經在目標的互動範圍裡時淡掉。材質 `Models/Hub/Materials/Fx_GuideDot.mat`（加算 Particles/Unlit，HDR 底色 2.5 吃 Bloom）與圓點圖 `Models/Hub/Textures/GuideDot.png` 只在不存在時建立；間距、大小、顏色、流速在 HubGuideData。
- 黃色「!」：HubUIBuilder 的 `GuideBadge` 在「技能樹」頁籤、技能節點樣板、裝備格樣板的右上角建圓（`Models/UI/Ui_GuideBadge.png`，只在不存在時產生）加「!」，`UI/GuideBadgeUI` 一閃一閃（真實時間）；顏色、大小、位移、閃爍在 HubUIData 的「功能引導的黃色「!」」，文字是 `ui_hub.guide_badge_text`。
- `Tools > Hub > Build Guide` 重建 `Guide` 物件、重建休息區介面、重跑 PlayerSpawnerBuilder.Wire 並存檔；Build Hub 在建介面之前也會跑。
- 背景驗收（Dec 11）：用沒用到的欄位 4（`StartNewProfile(3)`、MarkStoryIntroSeen、反射設 `prologueDone`、RecordBossDefeated `oiia_cat`、UnlockEquipment `captured_oiia`、AcceptQuest `spin_the_cat`）進 Hub 的 Play；`run_script` 掛 `EditorApplication.update` 驅動，反射呼叫 `HubManager.Open(村長)` 回報、`CloseStation`，再開營火點頁籤與節點（`Button.onClick.Invoke`）、開鐵匠鋪點裝備格；讀 `HubGuide.Target`、`GuideTrail.DotCount`、`ProfileStore.GuideBadges` 與各「!」的 activeSelf；離開用 `SceneManager.LoadScene("Hub")` 重進。畫面用 `ScreenCapture.CaptureScreenshot`。測前用 Unity 備份 `save*.json` 與 LastSlot，測完 `DeleteSlot(3)`、LastSlot 設回、比對其他存檔沒變。

## 內傷與設定頁（Dec 22，使用者決定）

- 內傷（所有 Boss，`PlayerHealth.InternalInjury`，0..目前血量，使用者決定；血量從別的路徑降低時內傷跟著壓到目前血量）：
  - 普通格擋與破防的那一下不扣血，原傷害 × (1 − `blockDamageReduction`) 變成內傷；`blockDamageReduction` 現在是 0（原傷害全部變內傷），耐力照扣。後判定改算格擋的那一下也變成內傷。
  - 有內傷時受到任何傷害（直接命中、掉進虛空），扣掉「全部內傷 + 這次的傷害」，內傷歸零（`LoseHealth`，扣血只走這一個函式）。傷害 0 的攻擊（怒吼推開、墜月衝擊波）不引爆。內傷跟目前血量一樣多時，再格擋也不會增加，下一次受傷就倒下。
  - 盾反消除血量上限 × `parryInjuryRecovery`（0.1）的內傷，最低 0。啃骨頭先消內傷、內傷消完剩下的才回血（`RecoverWithBone`，使用者決定；滿血但有內傷也能啃），反擊護符的回血（`Heal`）不影響內傷，內傷不會自己消退；重新套用數值而且補滿時（換裝、學技能、換角色）清掉。
  - 畫面：血條右端深紅色半透明的一截（`ResourceBar.pending`／`SetPending`，顏色 `BattleUIData.internalInjuryColor`），蓋住「下次受傷會一起扣掉」的血；事件 `PlayerHealth.OnInternalInjuryChanged`。只重建血條這一截用 `BattleUIBuilder.AddInjurySegment`。
  - F12「刀盾狗」頁可調格擋減傷比例與盾反消除內傷的比例。
- ESC 選單「設定」多「畫面與鏡頭」頁（`UI/DisplayPageUI`，標題畫面也有）：視角靈敏度 20%–300%、鏡頭震動 0–100%、視角上下反轉（存在 GameOptions，事件 `OnViewOptionsChanged`，預設與範圍在 `GameOptionsData`），顯示模式與解析度（直接用 `Screen`，打包版由 Unity 記住，編輯器裡沒有作用）。
  - 靈敏度是倍率，乘在 `PlayerStats`、`PhotoModeData` 的靈敏度上；上下反轉只看 GameOptions（`PlayerStats.invertY` 已刪）。震動強度乘在自由視角與鎖定兩台鏡頭的 `CinemachineImpulseListener.Gain`，所以所有震動來源一起縮放；`CombatFeedbackData.shakeScale` 照舊是開發端的總倍率。
  - 新的鏡頭或會轉視角的元件要接 `options`（`PauseMenuBuilder.Wire`）。單獨重建 ESC 選單時，標題畫面的 `TitleMenuUI.pauseMenu` 由 PauseMenuBuilder 接回。
- 背景驗收（Dec 22）：照「試玩回饋 4」的做法直接對 PlayerHealth `TakeDamage`，每下之前用反射清掉受擊後無敵、設 `IsBlocking`／`blockStartTime`；視角用虛擬手把推右搖桿量 `HorizontalAxis`／`VerticalAxis`（推太大會先頂到俯仰上限，看起來像沒反應）；重建場景物件後，跟 HEAD 的場景比對有沒有新變成空的引用。

## 大樹守衛的模型（Dec 23，使用者決定）

- 角色模型只有大樹守衛、村長、狂戰貓與 OIIA 貓換成正式模型，其他角色維持佔位模型（使用者決定：有特色）。模型照草圖做，腳本 `Art/Blender/assets/char/CH_TreeGuardian.py`（`blender -b --factory-startup -P <腳本>` 會重出預覽圖、.blend 與 FBX），部件與節點在 `docs/Art/CHARACTER_INTERFACE.md` 第 5 節。
- 改模型：跑腳本（加 `-- --dead` 出二階段預覽圖）→ Unity 匯入 → Tools > Prologue > Build Guardian→ Validate Prologue。FBX 第一次出現時 ArtLibrary 要先登錄（`ArtLibrary.Sync`），不然 Build Guardian 會停在「找不到模型」。
- 動作（`GuardianPoser`，使用者決定：每招的動作要分得出來）：上半身（`Torso`）、頭、肩甲與四條藤一起動，每招各有自己的蓄力與出手姿勢（掃擊、砸地、飛葉、落葉風暴、樹根突刺、樹根環、萬根、種子炸彈、呼喚孩子，另有頭暈垂下與二階段的咆哮）。手臂是 8 根骨頭的蒙皮藤條，後面的骨頭跟著前面的甩；肩甲照 `shoulderFollow` 的比例跟著手臂轉，不會跟藤條裂開。一次放出很多顆的招，衝擊間隔短於 `streamGap` 時不重做出手動作。姿勢只改外觀，招式判定、碰撞、數值都沒動。
- 藤條的蒙皮網格在 `Models/Guardian/Meshes`，由 Build Guardian 從 FBX 複製加上權重（每次覆寫內容）：改了手臂或背藤的形狀要重跑 Build Guardian，只匯入 FBX 不會更新。
- 二階段（使用者決定）：`GuardianFullPowerVisual.SetFullPower` 讓頭頂的葉子掉光（`Fx_GuardianLeafFall`）、樹枝換成帶裂縫光的枯枝角 `DeadAntlers`、呼叫 `GuardianPoser.SetFury`；身上與手臂的葉子照舊轉紅。
- 戰鬥亮度（使用者嫌偏暗）：守衛身上有兩盞只照自己的燈（`Lights/KeyLight`、`RimLight`，渲染層 6「Light Layer 6」，不投影子，不照地面與玩家），`PrologueCinematicStage` 跟著暗紅天色的進度開。燈的亮度與暗紅天色的濾色、飽和度都在 `PrologueCutsceneData`；這些值只在 `Apply(CinematicValue.Darkness, …)` 時套用一次，執行中改資產要再呼叫一次才看得到。
- 登場時符文的顏色讀材質 `Models/Guardian/Materials/Crack.mat`，換色只改材質。

## 村長的模型（Dec 23，使用者決定）

- 照草圖 `Art/草圖/村長/` 做：柴犬長老、紅色兜帽斗篷、白長鬍、掛提燈的手杖；身高約 1.8 m（使用者決定），手杖約 2.35 m。腳本 `Art/Blender/assets/char/CH_Chief.py`，部件與節點在 `docs/Art/CHARACTER_INTERFACE.md` 第 7 節。
- 本人要可愛（Dec 24，使用者決定）：圓臉把兜帽撐滿、微笑與腮紅、大圓肚子、短胖的手腳，顏色用大塊安靜的毛色，不要一格一格的雜色。眼睛照草圖：小小的深色杏仁形切面，不做大眼珠與反光（使用者決定：跟低面數風格不搭），張開時眼皮整片收掉。斗篷、兜帽、手杖、提燈是使用者喜歡的樣子，不要改；它們各自用 `reseed` 固定亂數，改身體時不會跟著變。
- 頭與身體是 `skin`：融合體外面照排好的點包一層皮，花色的邊界（`MASK`、`belly`）是一條折線，要改花色改這條線。
- 改模型：跑腳本 → Unity 匯入 → Tools > Hub > Build Chief（只重建村長並存檔；Build Hub 也走同一個 `ChiefBuilder.Dress`）。斗篷與鬍子的蒙皮網格在 `Models/Chief/Meshes`，由 Builder 複製加權重，只匯入 FBX 不會更新。
- 動作在 `Hub/VillageChiefPoser`（只改外觀，移動與對話流程仍在 VillageChief）：小碎步走路、看玩家、眨眼、玩家離遠就打盹、講話時張嘴加手勢（句尾「！」敲手杖、「？」摸鬍子）、有任務或剛走回原位時揮手；斗篷、鬍子、提燈是彈簧骨頭。
- 嘴巴只在逐字顯示時動：DialogueUI 經 `DialogueSession.ReportTyping` 回報，VillageChiefPoser 訂閱 `OnTypingChanged`，UI 與村長互不引用。新的對話介面也要回報。
- 村長的站點鏡頭在斜前方（`HubLayoutData` 的 cameraOffset）：臉在兜帽裡，從側面拍看不到。提燈的亮度與範圍也在 `HubLayoutData`（`chiefLantern*`），顏色跟燈籠柱共用。
- 兜帽後腦的布要鼓出來、下半面接近垂直：往內收的面整片背光，看起來會像破洞。

## OIIA 貓的模型（Dec 25，使用者決定四腳站立）

- 照 `Art/草圖/OIIA/OIIA四視角圖.png` 做，腳本 `Art/Blender/assets/char/CH_OiiaCat.py`，部件與骨架在 `docs/Art/CHARACTER_INTERFACE.md` 第 3 節。改模型：跑腳本 → Unity 匯入 → Tools > Boss > Build Boss → Tools > Cutscene > Build Intro → Build Throwables。關節位置在腳本開頭與 `Editor/OiiaCatModelBuilder` 各有一份，改一邊要改另一邊；身體與尾巴的蒙皮網格在 `Models/OiiaCat/Meshes`，只匯入 FBX 不會更新。
- 大小（使用者要大隻一點：耳尖 3.2 m）只由 `CH_OiiaCat.py` 的 `SCALE` 與 `OiiaCatModelBuilder.Unit` 決定，兩邊要一樣；只拍貓的演出鏡頭、鎖定高度、星星、電光、頭與屁股的受擊範圍都乘它，新加的東西也要照做。
- 換模型只改外觀：招式的傷害、時間、範圍、根物件的碰撞都沒動。根物件的位置在胸口下方，身體往後伸出約 2.1 m：頭與屁股另有受擊範圍，掛在骨頭上。
- 擋人的是 `Boss/BossBodyBlocker`（使用者回報會穿進身體後改的）：骨頭擺好後，用玩家自己的 CharacterController 把陷進「臀 → 胸」與「頭」兩段的玩家推出來，牆照樣擋得住。**不要改回掛在骨頭上的實心碰撞**：貓一直在轉身，實心碰撞會把玩家擠進牆裡，為了避開而在轉身時關掉就又穿模。衝撞、龍捲風、大迴旋用 `SetBodyCollision(false)` 時、跳離地面時不擋；玩家背後是牆推不動時，整隻往後讓（`makeRoom`）。改了體型或姿勢要重量：玩家往身體裡走、繞圈，看頂點陷進玩家的圓柱多深。
- `OiiaCatPoser` 的姿勢是一張張 `OiiaCatPose`（離站姿多遠），招式只呼叫原本的 `SetPaw`／`SetCrouch`／`SetLookUp`／`SetSpin`…，混合、彈簧、踩地、離地換成跳躍姿勢都在裡面。新的姿勢照這個做法加一張，不要在招式裡轉骨頭。拍擊舉起來的那隻就是下一下要拍的，拍完 `strikeHold` 秒收回。
- 破綻要看得出來：貓掌連拍的後搖在舔爪子（`SetAct(Lick)`），撞牆與頭暈是漩渦眼。新招的破綻也給它一個動作。
- 開場與轉階段是坐姿（`SetSitting`），開始轉、出招或走動就自己站起來。
- 第二階段（`SetEnraged`，換到 `electrified` 的階段時）：條紋的紅光是毛皮上面的第二層加算材質 `OiiaCat_Glow`，轉階段演出時跟著電光亮起來。條紋在模型上是同一張網格畫兩次（Renderer 有兩個材質），新的部件要發光就照 `OiiaCatModelBuilder` 加進 `FurParts`。
- 幻影是紫色（使用者的草圖），跟紅色預兆分得開；殘影照舊是紅色。兩個都用 `Assets/Art/Shaders/CatGhost.shader`。

## OIIA 貓的招式與連招（Dec 26，使用者確認的方案）

- 規格在 `docs/boss-oiia.md`（連招規則、第一階段的甩尾橫掃／頭槌／吐毛球／炸毛後跳，第二階段的陀螺連爪／殘影爪）；六個新招都是白光、可格擋可盾反。資料、連招規則、元件接線在 `Editor/OiiaCatMoveSetBuilder`（BossBuilder 的 partial），資產只在不存在時建立。
- 選招是 `Boss/OiiaCatMoveSelector`（接在 `BossController.moveSelector`），規則在 `ScriptableObjects/Boss/OiiaCatCombos.asset`（每招可以接哪些招、權重、接招時留多少破綻），一輪幾招在 `BossPhaseData` 的 combo／slowLink 欄位。大樹守衛沒有選擇器，照 BossController 原本的規則。
- **省下的破綻一定要還**：接招時縮掉的後搖累積起來，補在這一輪最後一招（`IBossMoveSelector.Recovery`）。加招、調權重時不要繞過它，玩家的反擊時間才不會變少。
- 落雷、衝撞有最小距離，玩家會一直追上來：要拉開距離用炸毛後跳（`retreatMove`），接招時容許近一點（`linkSlack`），不要讓貓倒退著走（走不贏玩家，3 秒後就跳過那招）。
- 新招繼承 `OiiaCatMove`（一個判定、一份地面範圍、預兆計時與鎖方向）；會旋轉的招覆寫 `Spins`，才算進「轉太多會暈」。招式要知道後面有沒有接招用 `NextInCombo`（有接就不擺後搖的動作）。
- 動作是 `OiiaCatPoser.SetAct(OiiaCatAct)`：一個動作一張姿勢，可以附帶尾巴、耳朵、眼睛；身體轉離正面用 `SetHeading`（繞圈走、甩尾前扭身），`ResetPose` 全部收掉。選擇器開始出招或被打斷時也會收，不然下一招會歪著身體出。
- 殘影爪的殘影要從貓那一側撲回來：鎖定著貓的人一直面向牠，從背後打來就擋不到。
- 龍捲風的外觀（Dec 26，只改外觀）：網格 `Editor/CatTornadoBuilder`、材質 `Assets/Art/Shaders/CatTornado.shader`，視覺參數在 `TornadoVortex`（重建 prefab 會蓋回程式裡的預設值）。灰黑加紅色，**不要改回白色**（白色是可格擋的預兆色）；朝鏡頭那一半的風帶會收窄、背面壓暗，貓才看得清楚；腳邊尖浪的外緣 = 判定半徑。這招期間不留紅色殘影（`BossMove.LeavesAfterimage`），原地高速旋轉時殘影會疊成一團。
- 量節奏：模擬玩家貼著打 60 秒，第一階段每分鐘約 21–23 招、第二階段約 20 招（每招 2–3 下），站著不動 2–4 %（改之前 14 招／11 招、26–32 %）；被打中次數跟改之前差不多。單場亂數大，看趨勢。

## OIIA 貓的大迴旋（Dec 26，使用者選定的方案）

- 規則是搶椅子，寫在 `docs/boss-oiia.md` 的「大迴旋」；數值全在 `GrandSpin.asset`（`GrandSpinData`），F12 招式頁能調。招式 `GrandSpinMove` 只管時間與判定，圈、紅光、衝擊波是 `Hazards/GrandSpinField` 加 `SafeZone`。
- **一拍的長度要跑得到**：`GrandSpinField.RunTime` 模擬玩家愣一下再追最近的圈，跑不到就拉長。改圈速、圈的距離或跑速之後要重跑「隨機站位、照規則追」的測試；算抄捷徑的時間會差一步，玩家不會那樣跑。
- 演出只訂閱 `GrandSpinMove.OnCue`（`GrandSpinCue`，往後加）：天空、落葉、鏡頭、大字在 `Cutscene/GrandSpinStage`，音樂在 BattleManager。招式不引用它們；沒有舞台時招式照樣能打。
- 天空漩渦用墜月的雲渦網格；狂暴期間留著淡淡一層（`linger`），貓倒下或招式中止才散。留著的東西只能在天上，不要有光或地面效果，會跟預兆混在一起。
- 鏡頭：玩家靠場邊時不能一直往後退，會退進樹林，所以離中央超過 `cameraRoom` 就改成加視野（`Fitted`）。鎖定時看的高度要扣掉貓升空的一半，不然腳邊的圈會掉出畫面。改構圖要同時看鎖定、自由視角、站在場邊三種。
- 場上只有兩種顏色：藍圈安全，紅色地面是「拍子結束會打到的範圍」，跟紅色預兆同一個意思。被選中的圈在拍子開頭當場碎掉（`GrandSpinField.Break`），**不要替快消失的圈另外上色或閃爍**：使用者試玩時把發黃閃爍的圈看成要站進去的目標。要引導就加強留下來的圈（光牆、光柱、`SafeZone.Call`）；光柱在玩家踏進圈裡時收掉，不擋貓和大字。
- 圈要等上一拍的判定結束才碎（`BreakTime` 不會短於 `hitWindow`），不然站在圈裡的人會被上一拍打到。留給玩家的餘裕調 `reactionTime`（一般人約 0.6 秒，多的就是餘裕），不要調 `beatTime`：已經站在藍圈裡時不用多等。
- 節奏靠音效自己撐（`sfx.oiia_cat.ult_*`），因為 `music.oiia_cat.battle` 還沒有檔案；放進音樂之後要在前景再聽一次會不會打架。加新的招式音效後要跑 Tools > Feedback > Build Combat Feedback，只重建 Boss 不會登記音效。
- 背景測試要先真的轉階段再出這招：在第一階段把血量設到 1000 以下硬出，轉階段的演出會把玩家推開，看起來像追不到圈。

## 狂戰貓的模型（Dec 24）

- 沒有草圖，照企劃書「外型」做：深灰長毛的大貓、白胸毛、右眼舊刀疤、左耳缺角、左肩厚肩甲、紅腰布（掛一根魚骨）、比身高還長的重刃刀（刀面刻拉米精靈體「墜月」）。腳本 `Art/Blender/assets/char/CH_BerserkerCat.py`，跟村長共用的毛皮工具在 `Art/Blender/lib/fur_kit.py`；部件與支點在 `docs/Art/CHARACTER_INTERFACE.md` 第 8 節。
- 改模型：跑腳本 → Unity 匯入 → Tools > Berserker Cat > Build Boss。關節位置在腳本開頭與 `Editor/BerserkerCatModelBuilder` 各有一份，改一邊要改另一邊；軀幹、四肢、尾巴的蒙皮網格在 `Models/BerserkerCat/Meshes`，由 Builder 複製加權重，只匯入 FBX 不會更新。
- 二階段的炸毛（Dec 25，使用者嫌原本太亂）是一圈往後順的鬃毛加背、肩、髖幾撮，由大片的毛疊成；不要改回一根根往外刺的細尖刺。尾巴蓬起來的幅度在 `BerserkerCatModelBuilder`。
- 動作（Dec 25，使用者覺得原本有幾個表現不好）：姿勢之間用彈簧（`Boss/BerserkerCatMotion`），所以有起步、衝過頭、收勢，不會瞬間到位後定格。**只改外觀，判定、時間、踏步、傷害都沒動**，姿勢再改也要守這一條。
  - 一招的寫法：`SetMovePose(蓄力, 幾秒到位)` 停住時會繼續繃緊、發抖 → `Swing(收尾, 秒, 中途經過的姿勢, 中途占多少時間, 揮完停下的姿勢)` → 後搖。第 1 個參數給 null 就是揮回目前的架式。數值放 `BerserkerCatPoser` 的姿勢清單，順序照 `BerserkerCatMovePose`（往後加）。
  - 腳踩在地上不滑（`BerserkerCatFeet`）：離該站的位置太遠才跨步。跳起、旋轉、四足衝刺不踩地。
  - 動作 `Dash`（四足衝刺）、`Sidestep`（墊步）、`Hurt`（被投擲物打斷）由選擇器與招式切換；握柄姿勢的握點高度要維持 1.2 m（= 場上的刀插地時的握點）。
  - 轉階段：選擇器離開招式時會重設動作，所以 `BerserkerCatTransition` 排在它後面執行（`DefaultExecutionOrder(50)`），不然開頭的單膝跪地不會出現。眼睛變紅時抬頭瞪過來是 `KneelGlare`。
  - 塵土 `Fx_BerserkerDust` 是受光的低面數土塊、刮地火花是 `Fx_BerserkerSparks`（`HazardBuilder.BuildBerserkerFx`，每次覆寫）；原本的半透明圓球不要再用。
  - 調動作要連拍整招（蓄力、出手、收勢各幾格）看，單張姿勢好看不代表動起來好看。
- `BerserkerCatPoser` 另外照姿勢算：握刀換成拳頭、空手換成張開的爪子（靠近地面時平貼）、腳掌貼地與踮腳、肩甲跟著左臂、腰布被大腿頂開、鈴鐺往下垂、眨眼；手伸到身體另一側時手肘改往前彎（`elbowCross`），前臂才不會從胸口穿過去。
- 尾巴豎直炸毛的提示往左倒（`tailBristleLean`）：直直豎在頭後面，從正面看會像頭上戴了東西。
- 預兆閃光的亮度（`FlashIntensity` 0.4）比膠囊佔位低：色票材質本來就亮，太強會看不到花紋。
- 第二階段（使用者決定）：眼睛發紅光加黑色細瞳（`rageEye*`，臉上有一盞小紅燈、眼睛拖紅色光軌），刀的鐵殼炸開換成一彎血月刃。眼睛本來就是紅的，所以不可格擋的紅眼閃改成放大 1.6 倍、整張臉照紅；再改眼睛或閃光的顏色時，要拍 10 m 外的對照圖確認分得出來（HDR 太高會變黃或變粉紅）。
- 刀的外觀只由 `Boss/BerserkerCatBlade`（掛在 `SwordModel`）管：鐵刀 → 裂紋亮起 → 炸開 → 血月刃、碎鐵片飄浮、火星。擲刃與刀月是 `SwordModel` 的複本、各有一份，刀月的一開始就是血月刃；`Bell` 要是 `SwordModel` 的直接子物件。招式不要自己放紅色火星（刀自己會冒）。
- 編輯模式連拍好幾個姿勢時，SkinnedMeshRenderer 要開 `forceMatrixRecalculationPerRender`，不然蒙皮停在前一個姿勢。

## 狂戰貓的招式與接招（Dec 25，使用者確認）

- 六個新招（規格在 `docs/boss-berserker-cat.md` 第 15–20 招，全部白光）：拖刀衝斬、突刺、肩撞、躍肩劈（`Moves/Phase1/`）、十字月牙、瞬身背斬（`Moves/Phase2/`）。資料、架式表的候選、元件接線在 `Editor/BerserkerCatMoveSetBuilder`（BerserkerCatBuilder 的 partial），都只在不存在時建立；架式表已經有拖刀衝斬就不再改權重。
- 新的一刀繼承 `BerserkerCatSwordMove`：直線範圍用 `BerserkerCatSwordData.lineWidth`（> 0 時地上與判定都是 reach × lineWidth 的長方形），鎖方向覆寫 `TracksTarget`，砍進地面的效果放 `OnSwingEnd`。預兆長度會變的招（拖刀衝斬照距離算）要讓 `TelegraphTime` 在 BeginTelegraph 之前與之後算法一致，BossController 會先讀。
- 接招節奏都在 `BerserkerCatMoveSelector`，數值在 `Stances.asset` 的 chain／openerRepeat／prowl 欄位（F12「架式」頁）：
  - `TrimRecovery`：不是懲罰窗口的後搖縮到 `chainRecovery`，省下的秒數（`chainDebt`）在不接招時補回架式維持，所以玩家的反擊時間不變。新招的後搖要經過 `BerserkerCatMove.Chained`（基底已經做）；是懲罰窗口就勾 `recoveryIsPunishWindow`。
  - 接下一招前抽快接／慢接（`Activity.Poising`）；`mustFollowUp` 的招（架刀、肩撞）立刻接，而且不會接同一招。
  - 墜月流程（`MoveChoiceSource.Finisher`）與沒有架式表時（F3 測試）不縮後搖。
- 動作（只改外觀）：`BerserkerCatPoser.walkPoses` 是踱步輪流換的四種拿刀樣子；動作 `Prowl`（在架式裡走動，跟 `hold*` 姿勢來回換重心）、`Stalk`（壓低逼近）；`Gait` 讓刀與上身跟著步伐晃；拔刀的使勁由選擇器的 `TickPullOut` 依拔刀時間的比例播。
- 多道範圍重疊時用 `GroundTelegraph` 做層次，不要疊兩份一樣亮的：`SetStrength`（還沒輪到的畫淡）、`SetCover`（交叉處只看得到壓在上面的那一道，用掉第三個安全圈的位置）。做法看 `BerserkerCatCrossWaveMove.Layer`；使用者決定兩道都要看得到，不要改成一次只亮一道。
- 血月刃的刀光與劍氣（只改外觀）：網格與 prefab 在 `Editor/BerserkerCatMoonSlashBuilder`。招式放刀光一律 `TimedFx.Spawn(Poser.BladeFx(prefab), …)`，刀覺醒後由 `BerserkerCatBlade.Fx` 換成對應的血月版；飛出去的劍氣用 `BerserkerCatWaveFx`（`Show(Poser.BladeAwakened)`、`Place`、`Hide`）。月身用蓋色材質、顏色要很暗（招式的顏色會乘約 3 倍；太亮會變粉紅），刃口保持白色（白光 = 可格擋）。
- 改了招式後量節奏：模擬玩家打 120 秒，比每分鐘出手數、被打中次數、起手種類、刀尖靜止比例（數字在企劃書「實作進度」最後一條），單場連段只有十幾次，看趨勢不看小數。

## 工作流程

1. 一個任務開一次對話。開始前先讀這份檔案，以及 `docs/boss-oiia.md`（T0–T16）、`docs/hub-progression.md`（T17–T34）或 `docs/boss-berserker-cat.md`（T35 起）的對應章節。
2. 先列計畫，確認後再實作。
3. 實作完依序確認：Unity 編譯沒有錯誤 → 進 Play 模式驗收（下表）→ 通過後 commit，訊息格式 `T<n>: <摘要>`，然後才做下一個任務。
4. 每個任務收尾都要檢查：
   - Console 沒有新的錯誤或警告。
   - 新程式沒有寫死的玩法數值。
   - 執行期程式沒有 Find 系列呼叫：`rg "Find(Any|First)?Object(s)?(OfType|ByType)|GameObject\.Find|FindWithTag" Assets/Scripts --glob "!Editor/**"` 應該沒有結果。
   - T17 起：T0–T16 的驗收沒有壞掉（照 `docs/playtest-checklist.md` 快速跑一輪）。

## 任務驗收

T0–T16 在 `BossArena` 場景進 Play 模式驗收；T17 起從 `Hub` 場景進 Play（要進 BossArena 時走傳送門）；T35 起的狂戰貓可以直接在 `BerserkerCatArena` 按 Play，或從傳送門進去（Dec 4 起擊敗 OIIA 貓才能選）。

| # | 任務 | 驗收方式 |
| --- | --- | --- |
| T0 | 專案骨架與 CLAUDE.md | Console 沒有錯誤；刀盾狗站在南側出生點（離中心 8 m）；從中心往 8 個方向打射線，都在約 12 m 處打到 `ArenaWall`；天空是暗灰藍的雷雲佔位 |
| T1 | 玩家移動、鏡頭鎖定、翻滾、耐力 | 依鏡頭方向以 5 m/s 移動；中鍵鎖定 20 m 內的假 Boss，鎖定時繞行，再按一次解除；Left Alt 翻滾 3 m、前 0.3 秒無敵、耐力 −25；耐力每秒回 30、舉盾時 10（T12 改為上限 75、每秒回 12、舉盾 1 秒後 30）；數值都在 PlayerStats |
| T2 | 玩家攻防與傷害系統 | 對木樁打出 10 / 10 / 16 三段，第三段前踏；長按 0.8 秒重擊 35、耐力 −30；舉盾擋正面 120°、減傷 80%，耐力歸零破防 1 秒；命中前 0.15 秒內舉盾判定盾反（免傷、停頓 0.1 秒）；R 回 40 HP，每場 3 次（T12 改為可累積、最多持有 3 根）；Space 跳躍約 1.2 m |
| T3 | Boss 狀態機、招式資料、選招 AI | 假招式跑完 Idle → ChooseMove → Telegraph → Active → Recovery 循環；選招依距離 → 冷卻 → 加權隨機，且不連出同一招；固定開場序列生效；F1–F4 都可用 |
| T4 | 第一階段 5 招與危害物件 | 用 F3 逐一觸發 5 招；可擋招閃白光、不可擋招閃紅光，格擋與盾反判定正確；迴旋衝撞撞牆後硬直 2 秒；開場固定序列為 迴旋衝撞 → 貓掌連拍 → 魔法陣落雷 |
| T5 | 失衡值、頭暈、處決 | 盾反 4 次讓 Boss 頭暈；頭暈中傷害 ×1.5；F 處決造成 150；處決或頭暈結束後失衡值歸零；3 秒沒有增加後每秒 −8 |
| T6 | 開場動畫 | 14.5 秒照分鏡播完 7 個鏡頭，期間輸入鎖定；結束後直接接迴旋衝撞；第二次挑戰起長按 Space 1 秒可跳過 |
| T7 | 轉階段演出與第二階段強化招式 | F1 把 Boss 設為 1001 再打一下：清除 Hazard、Boss 無敵、輸入鎖定，播完 5 步驟演出；音樂 1.2 倍速；4 個強化招可用 |
| T8 | 龍捲風、幻影分身、終極技、狂暴 | HP 首次 ≤ 400 觸發大迴旋一次，落地頭暈 3 秒；之後進入狂暴（出招間隔 0.3 秒、冷卻 ×0.75、音樂 1.3 倍速）；龍捲風、幻影分身可用 |
| T9 | 戰鬥 UI 與勝敗流程 | 玩家血條、耐力條、骨頭次數、Boss 血條（50% 與 20% 刻度）、失衡條都隨事件更新；BOSS FIGHT 字卡；勝利畫面；失敗可重試，重試後可跳過開場 |
| T10 | 平衡測試與收尾 | F12 面板能即時調整數值；完整打通 3 次，通關時間 4–5 分鐘 |
| T11 | 打擊回饋（音效、鏡頭震動、預兆音效） | 揮刀、命中（輕、第三段、重擊、處決分級）、格擋、破防、盾反、受擊、翻滾、跳躍、啃骨頭有音效；白光預兆「叮」、紅光預兆嗡嗡聲；Boss 撞牆、落地、衝擊波、落雷、龍捲風、大迴旋落地、頭暈、倒下有音效與鏡頭震動；盾反停頓與勝利慢動作照舊 |
| T12 | 刀盾狗耐力與骨頭累積 | 耐力上限 75：滿耐力連續翻滾 3 次，第 4 次要等耐力回到 25；耐力每秒回 12，舉盾滿 1 秒後每秒 30（耐力條變青色）；刀命中 +0.05 根、處決 +0.3 根、被打中／格擋／破防 +0.02 根（盾反、閃過不算），湊滿一根有音效，持有 3 根時不累積；HUD 骨頭下方有累積進度條；F12「刀盾狗」可調這些值 |
| T13 | ESC 選單（設定、重新挑戰、退出） | Esc／手把 Start 開關選單，開著時遊戲暫停（演出也停住）、音效暫停、音樂照播；設定 → 按鍵設定（鍵鼠主要／次要兩欄、控制器一欄，改完立刻生效、重進 Play 還在、同鍵互換、恢復預設）、音量設定（主音量、音樂、音效即時生效並保存）、開發者模式開／關（關掉後 F1–F12 與 Debug 面板都沒有）；重新挑戰與退出遊戲先確認，重試後可跳過開場；頭暈與跳過提示顯示目前的鍵 |
| T14 | 戰鬥提示與演出（alpha 1.0.0 回饋） | Boss 頭暈時失衡條從左右往中間收縮，收到中間時頭暈剛好結束；頭暈時 Boss 胸口出現紅色處決標記（鎖定菱形先藏起來）；按鍵盤或滑鼠時處決、啃骨頭、跳過、選單返回的提示是鍵鼠的鍵，按手把時換成手把的鍵，改鍵後跟著變；轉階段第一次不能跳過，同一次執行第二次起可以長按跳過，跳過後法陣全紅、電光、音樂 1.2 倍、玩家在 10 m、進入第二階段；大迴旋每個安全圈中央各有一面漂浮盾牌 |
| T15 | 難度（簡單模式）與選單秘技（alpha 1.0.0 回饋） | 預設困難，行為與 alpha 1.0.0 相同；ESC 主選單「難度」頁標出目前難度（不列差異說明），選另一個先確認（確認框文字不超出面板）、確定後重新挑戰；重進 Play 難度還在；簡單模式下翻滾無敵 +0.1、盾反 +0.05、失衡值累積 ×1.15、衰減 ×0.85、出招預兆 +0.15（貓掌第一下 +0.2）、龍捲風速度 ×0.9、雙重衝擊波間隔 +0.1；開發者模式預設關、設定頁沒有開關，選單裡輸入 ↑↑↓↓←←→→ A B（鍵盤或手把）後出現開關與提示、重試後還在；player 編譯（有 `BOSSFIGHT_DEV_TOOLS`）包含 Debug 程式 |
| T16 | 戰敗畫面（alpha 1.0.0 回饋） | F7 讓玩家倒下：中央大字「菜」剛出現白色、逐漸轉紅；下面中字「就多練」（白），「菜」到「就多練」與「就多練」到重試按鈕的間距相等；重試按鈕下面是橫排成一行小字的剩餘血量、戰鬥時間、挑戰次數，再下面是灰色小字「真打不過我們選單裡有簡單模式喔 :))」（簡單模式不顯示）；勝敗畫面都沒有「Enter 確認」提示；沒有「刀盾狗倒下了」；重試照常；F6 勝利畫面版面不變 |
| T17 | 存檔與場景流程 | 新增空的 Hub 場景（地板＋傳送門方塊）；Build Settings Hub 0、BossArena 1；從 Hub 走到傳送門按 E 進 BossArena；勝利後 `save.json` 記錄擊敗 OIIA 貓；勝敗畫面與 ESC 選單「返回休息區」可回到 Hub、出生在傳送門前；關掉重開紀錄還在；壞檔會備份並開新檔；開發者模式可重置存檔 |
| T18 | 角色 prefab 化與生成接線 | 刀盾狗變成 prefab，BossArena 與 Hub 都由 PlayerSpawner 生成；T0–T13 驗收全部照舊（開場、轉階段演出、鎖定、處決、HUD、F12、ESC 選單）；Timeline 編輯模式仍可預覽；執行期沒有 Find 系列呼叫 |
| T19 | 角色定義與數值管線 | CharacterRoster、CharacterDefinition、StatModifier、PlayerEffect；刀盾狗從定義載入；Debug 加一個測試修正（血量 +20、跑速 ×1.2）時 HUD 血條上限、實際跑速、F12 面板都反映；關掉後回到原值；`PlayerStats.asset`（T19 起是 `Progression/Characters/DaoDunDogStats.asset`）沒有被改到 |
| T20 | 休息區場景 | HubBuilder 照草圖建出邊界、樹木、隱形牆、四個站點佔位、小路、傍晚天色與營火光；走不出邊界；靠近站點出現互動提示（顯示目前的鍵），離開消失；開介面時輸入鎖定、游標放開、鏡頭切到站點鏡頭；休息區 ESC 選單只有繼續、設定、退出 |
| T21 | 營火與角色切換 | 按 E 坐下、鏡頭拉近；「角色」頁列出已解鎖角色（開發者模式多出測試狗）；切換後外觀、數值、HUD 都換成新角色，位置不變；存檔記住目前角色，重開與進 BossArena 都用它 |
| T22 | 裝備系統與鐵匠鋪 | 鐵匠鋪介面顯示目前角色的欄位（刀盾狗 2 格、測試狗 1 格）；Debug 解鎖兩件測試裝備後可穿脫；厚皮項圈讓血量上限 +20；反擊護符盾反回 5 HP（F12 木樁或 Boss 驗證）；換角色後各自的穿戴保留；數值差異預覽正確 |
| T23 | 技能樹 | 營火「技能樹」頁顯示刀盾狗 5 個節點與連線；前置與點數不足時不能學；學「骨頭收藏家」後持有上限 4；重置退回全部點數；測試狗的樹與點數使用分開記錄 |
| T24 | 村長任務與首通獎勵 | 第一次進休息區村長自動講開場；之後村長頭上「!」；接「轉暈那隻小笨貓！」→ 打贏 OIIA 貓 → 勝利畫面顯示首通獎勵（技能點 ×3、厚皮項圈）→ 回休息區村長「?」→ 回報拿到技能點 ×2、反擊護符；第二次打贏不再給首通獎勵；鐵匠鋪新裝備標「新」 |
| T25 | 序章場景與開機分流 | 見 `docs/prologue.md` 的 T25 測試表；Boot 場景依存檔分流到序章或休息區 |
| T26 | 菊花老師與小樹精 | 見 `docs/prologue.md` 的 T26 測試表 |
| T27 | 六步教學流程 | 見 `docs/prologue.md` 的 T27 測試表與 `docs/prologue-fix-playtest.md` 的 G＋H＋I（開場演出、對話鏡頭、示範、伏筆） |
| T28 | 大樹守衛一階段與萬根齊發 | 見 `docs/prologue.md` 的 T28 測試表與 `docs/prologue-fix-playtest.md` 的 A–C |
| T29 | 二階段與勝利獎勵接口 | 見 `docs/prologue.md` 的 T29 測試表 |
| T30 | 演出與休息區交接 | 見 `docs/prologue.md` 的 T30 測試表；村長開場講完直接接任務（I2） |
| T31 | 四個存檔欄位 | 編輯器的舊 `save_editor.json` 搬成欄位 1、進度照舊；`StartNewProfile`／`SelectSlot`／`DeleteSlot`／`PeekSlot` 讀寫各自的檔案、互不影響；壞檔備份成那一格的 `.bak.json` 並開新檔；直接在 Hub 按 Play 用上次的欄位；打包版的欄位檔名跟編輯器分開，不遷移舊 `save.json`；Assets 裡有 `save*.json` 時打包會停止 |
| T32 | 標題畫面場景 | 從 Title 場景按 Play：刀盾狗坐在營火前的圓木上、火堆在前景，兩者都在畫面右側；左上「刀盾狗大冒險」、左下開始遊戲／設定／退出遊戲（鍵盤、手把上下導覽）；背景沒有村長、沒有碰撞；重跑 Build Hub 後標題背景跟著重建 |
| T33 | 存檔欄位面板與進場 | Build Settings 第 0 個是 Title；開始遊戲 → 四格存檔欄位（角色、進度、最後存檔時間或「空存檔」）；選一格後下方出現載入／刪除，空欄位是新遊戲、刪除不能按；在已選的欄位再點一下直接載入；新遊戲進序章、序章完成的存檔進休息區營火旁；刪除先確認；設定打開 ESC 選單的設定頁（沒有重置存檔），返回後選回「設定」；Hub、BossArena、序章的 ESC 主選單有「返回標題畫面」，確認後回標題 |
| T34 | 傳送門的大樹守衛重複挑戰 | 任務「轉暈那隻小笨貓！」完成前，傳送門清單的「大樹守衛」是血紅色、不能選，中央金色鎖、四條金色鎖鏈到四個角；完成後第一次打開清單，鎖與鎖鏈震動後碎裂、碎片掉出畫面，之後可以選，再打開不重播；出發後跳過教學，播守衛登場再開戰；打贏播勝利演出，勝利畫面「再挑戰」「返回休息區」，序章結果與獎勵不變、清單顯示「已擊敗」；倒下是「菜／就多練」戰敗畫面（重試、返回休息區）；重試後登場可以長按跳過；ESC 選單多「重新挑戰」「返回休息區」；直接進序章的流程與選單照舊，OIIA 貓的出發照舊 |
| T35 | 狂戰貓：企劃書、場景、入口 | `docs/boss-berserker-cat.md` 收進專案並寫上已確認事項；Build Arena 建出 `BerserkerCatArena.unity`（序章佈景、沒有序章角色與演出）並排在 Build Settings 第 4 個；開發者模式開著時傳送門清單最後多一列「狂戰貓」、關掉時沒有；出發後在南側出生、走不出牆；ESC 選單是繼續、設定、返回標題畫面、退出遊戲，返回標題正常；Console 沒有錯誤；T36–T46 見企劃書的任務安排 |
| T36 | 狂戰貓：佔位模型與戰鬥流程 | Build Arena（或 Build Boss）後在 `BerserkerCatArena` 按 Play：場地中心站著約 3.1 m 的持刀貓（刀比身高長、柄尾鈴鐺、左肩肩甲、腰布、尾巴、左耳缺角、胸口白毛、刀疤），面向玩家轉身、不出招；F8 逐一切換 7 種架式，從 10 m 外看得出刀在哪（無：刀尖拖在右前方地上；左上：扛在左肩；右後：右後方往外伸；上：舉在面前刀尖朝上；丟出：空手半四足；落地：蹲低砍進地面；回整：拄刀甩頭）；F9 尾巴豎直炸毛／飛機耳／紅眼閃／搖臀，F10 踱步／理毛／暈眩跪地；失衡值滿時自己跪地插刀；鎖定構圖框住整隻貓、標記在胸口；HUD 名稱「狂戰貓」、血條刻度 50% 與 25%；F1 後再打一下進入佔位轉階段（無敵 2 秒）→ 第二階段；F6 勝利畫面（「狂戰貓 討伐成功」）、F7 戰敗畫面，重試與返回休息區正常，挑戰次數跟 OIIA 貓分開算；ESC 選單有重新挑戰、返回休息區、難度；OIIA 貓、序章、休息區照舊 |
| T37 | 狂戰貓：架式選招框架 | 在 `BerserkerCatArena` 按 Play：Boss 依架式 × 距離出假招式（左邊 Debug 面板顯示架式、連段、候選權重），Console 的架式轉換都在企劃書第一階段的轉換表裡；不派生時維持上限到了才收刀（右後 1.0 + 0.6 秒）、落地 0.5 秒後拔刀 1.0 秒進右後；連段到 4 招必定收刀、回到無後踱步 1.0–1.5 秒才開始下一輪；同招不連續超過 2 次、擲刃一次連段一次、空手動作之後必定取刀；失衡滿 → 暈眩 → 回整 → 怒吼 → 無；第二階段連段上限 6、喘息 0.5–1.0；F12 能調架式維持上限與連段數值；OIIA 貓、序章、休息區照舊 |
| T38 | 狂戰貓：玩家受擊反應 | 在 `BerserkerCatArena` 用 F11 逐級打（Shift+F11 換）：小推 0.45 m、立刻能出動作；中推 1.35 m、硬直 0.4 秒；大仰躺推 2.7 m、躺 0.2 秒後起身 0.8 秒；極大被擋下後滑 3.6 m、沒擋下擊飛 2.8 m 高 3.6 m 遠、落地倒地；地面擊飛 1.4 m 高 2.7 m 遠、落地倒地；壓制仰躺不能動、連抓 3 下都打得到、最後踢開 2.7 m 倒地；空中被小、中打到照原本的 2.5 m 空中擊飛；F12「刀盾狗」頁能調這些值；OIIA 貓、序章、休息區的受擊照舊（受擊 1.2、空中 2.5、格擋 0.6、盾反 0.25） |
| T39 | 狂戰貓：持刀招式 | 在 `BerserkerCatArena` 用 F3 逐招：架刀沒有白光與叮聲、維持 0.3–1.5 秒、放刀前刀刃反光，接快速斜砍（預兆 0.25）；斜砍 12 傷害、小（中距離時突進 1.8 m）；反手斬 9.6、小；上斬 19.2、刮地火花與尾巴炸毛，格擋後滑 3.6 m 停頓 0.10 秒，命中擊飛 2.8 m 停頓 0.15 秒接 0.3 秒慢動作，盾反只停 0.1 秒；水平斬 16.8、轉一圈、大（倒地）、轉完踉蹌；預兆都是白光、地上扇形或圓形填滿時判定；自然打鬥出現連段 斜砍 → 上斬、斜砍 → 水平斬、斜砍 → 反手斬 → 斜砍（快）→ 上斬、架刀 → 斜砍（快）→ 水平斬；上斬被擋後跳斬 +20、命中擊飛後理毛或收刀、補血時斜砍 +20；F12 能調這些招式；OIIA 貓、序章、休息區照舊 |
| T40 | 狂戰貓：跳斬、擲刃、取刀 | 在 `BerserkerCatArena` 用 F3 逐招：跳斬紅光、飛機耳、紅眼閃、哈氣聲，紅色落點圈前 0.6 秒跟著玩家、之後鎖住，落地 24 傷害、大（倒地），舉盾照樣被打中，鎖定後移開就打不到，落地強烈震動、裂痕與煙塵，結束進落地；擲刃白光、鈴鐺急響、地上白色路線，刀飛到玩家的位置（最遠 7.2 m、撞到場邊插在邊緣）、14.4 傷害、中，被格擋時插在玩家前方 1.8 m，Boss 進丟出、手上沒有刀；玩家在刀插點 2.7 m 內是拔刃斬（衝到刀旁、龜裂發光、18 傷害、地面擊飛），以外是瞬刃劍氣（殘影消失時無敵、在刀旁現身、1.8 × 10.8 m 白色長方形、15.6 傷害、中、刀痕），Boss 一定回到刀旁；鈴鐺是 3D 音效（揮刀、急響、飛行、消失）；自然打鬥出現連段 3（斜砍 → 上斬〔被擋〕→ 跳斬 → 水平斬）與 8（斜砍 → 擲刃 → 瞬刃劍氣 → 上斬）；F12 能調這些招式；OIIA 貓、序章、休息區照舊 |
| T41 | 狂戰貓：空手招 | 在 `BerserkerCatArena` 用 F3 逐招（先用擲刃讓 Boss 進丟出）：貓爪連擊左爪、右爪、撲抓各閃一次白光與叮聲，地上扇形填滿時判定，每下 4.8、反應小、小、中，擋下三下都扣 20%、盾反三下都免傷，共往前約 1.8 m，撲抓前身體壓低；飛撲壓制伏低搖臀時紅光、紅色路線跟著玩家，停頓開始時飛機耳、紅眼閃、哈氣聲、方向鎖住，舉盾照樣被撲中，鎖定後側移就撲空（往前滑、1.0 秒後搖），撲中後仰躺被連抓 3 下、踢開 2.7 m 倒地，總共 26.4 傷害；壓制中 Boss 暈眩時玩家立刻起身；每次丟出最多一個空手動作，之後一定取刀；自然打鬥出現連段 6（斜砍 → 擲刃 → 貓爪連擊 → 拔刃斬）、7（斜砍 → 上斬 → 擲刃 → 飛撲壓制 → 取刀）、9（斜砍 → 擲刃 → 飛撲壓制 → 瞬刃劍氣）；F12 能調這些招式；OIIA 貓、序章、休息區照舊 |
| T42 | 狂戰貓：失衡、暈眩、回整、怒吼 | 在 `BerserkerCatArena`：格擋斜砍 +10、盾反 +17.5、破防與直接命中 0；懲罰窗口（收刀、拔刀、水平斬踉蹌、擲刃後仰、貓爪撲抓後、飛撲撲空）內打中輕 +5、重 +15，窗口外 0；刀不在手上時 × 1.2（擲刃本身不乘）；不可格擋招不累積；滿 100 暈眩 3 秒（單膝跪地插刀）、受傷 × 2、可處決；3 秒後每秒 −10（第二階段 −15、上限 130）；暈眩結束 → 回整 → 怒吼（紅光、3.6 m 紅圈填滿時推開、倒地 2.7 m、無傷害、衝擊波與塵土、輕震）→ 無；自然打鬥能從開打打到第一階段結束；F12 能調失衡規則與怒吼；OIIA 貓（盾反 4 次頭暈、每秒 −8）、序章、休息區照舊 |
| T43 | 狂戰貓：第二階段 | 在 `BerserkerCatArena` 把狂戰貓打到 1200：跪地插刀 → 臉部特寫、眼睛變紅 → 全身炸毛咆哮（3.6 m 內推開倒地、無傷害）→ 舉刀、鐵殼炸開露出血月刃（5.1 秒），失衡值清空、上限 130、衰減 −15、剪影大 10%；重試後第二次轉階段可以長按跳過（OIIA 貓分開算）；第二階段前搖 × 0.8（不低於 0.2）、維持 × 0.7、後搖 × 0.75（不低於 0.5）、右後與落地的收刀／拔刀權重減半；F3：回旋擲刃去程、回程各 12（中），回程從背後來時要轉身才擋得到；狂嵐旋斬三圈各 9.6（中、格擋推 0.45、失衡 8）＋收尾 19.2（極大、失衡 20），白圈一圈一圈往前畫、橫移可避開，冷卻 20、沒派生頭暈搖晃 1.2；連續跳斬第二次追蹤 0.4、鎖定 0.5；水平斬約 30% 轉 2 圈；刀與劍氣帶紅色火星；自然打鬥出現連段 10、11、12；第一階段、OIIA 貓、序章、休息區照舊 |
| T44 | 狂戰貓：終結技墜月 | 在 `BerserkerCatArena` 把第二階段的狂戰貓打到 600（25%）：血量鎖在 600、再打不下去；目前的招打完（暈眩中就等暈眩結束、跳過回整與怒吼）觸發：歸位（後躍到中央、紅圈、推開倒地）→ 三裂（三次跳斬，每次落地掀起一塊約 4.65 m 高、2.7 m 寬的岩板，離場地邊緣至少 3.6 m、兩兩至少 5.4 m，站著不動時往外偏）→ 升月（刀擲上天化為血紅刀月，場地轉暗、音樂淡出，Boss 隱入黑暗只剩紅色貓眼、不能鎖定）→ 月巡 8 秒（刀月沿場地上空繞半圈、影子跟著轉，被月光照到連續 1.5 秒 Boss 撲出：紅光、哈氣、9.6 傷害、中；撲上岩板「哚」愣住 0.8 秒）→ 刀月停在離玩家最遠的邊緣，鈴響三聲（任一點跑到影子的時間 + 0.5 超過 3 秒就拉長倒數）→ 第三聲判定、慢動作、血紅月牙劈下：影子外即死（格擋、翻滾、F2 都沒用），畫面上的影子就是判定範圍（冷藍描邊是胸口的安全範圍）→ 岩板崩解、Boss 落回中央力竭（失衡值填滿、暈眩 5 秒、可處決、鎖血解除）、場地與音樂恢復；觸發到力竭 Boss 無敵、不累積失衡；被劈死：定格 0.5 秒後全黑「月落」畫面、重試按鈕「從第二階段重試」，重試從第二階段（1200）開始、不播轉階段，從休息區進來或打贏後從頭開始；F1 第二階段設到墜月門檻 + 1、F3 指定墜月觸發整套、F12 能調墜月；OIIA 貓（大迴旋、重試）、序章、休息區照舊 |
| T45 | 狂戰貓：登場演出、鏡頭與音效規範 | 在 `BerserkerCatArena` 按 Play：登場 10.5 秒——狂戰貓趴在刀上睡覺（呼嚕）、狗走進來 → 耳朵轉動 → 伸懶腰（側面看得到整把刀）→ 坐起來打哈欠（張嘴）→ 單手拔刀扛上左肩 → 仰拍咆哮（字卡「BOSS FIGHT／狂戰貓」）→ 放下刀成「無」，混回戰鬥視角後開打；第一次不能跳過，重試後長按 Space 可以跳過（直接開打、狗在走位終點）；OIIA 貓的開場照舊（看過開場兩隻 Boss 分開記）；戰鬥中：上斬被格擋鏡頭略拉遠、命中擊飛鏡頭跟著玩家上升，跳斬起跳上仰（看得到空中的貓與落點圈）、落地強烈震動 0.3 秒，狂嵐旋斬拉遠，暈眩輕微拉近，墜月歸位拉遠到全場、升月仰拍；踱步、理毛、喘息、月巡時低沉呼嚕；F12 能調鏡頭重點與呼嚕間隔；OIIA 貓、序章、休息區照舊 |
| T46 | 狂戰貓：平衡與收尾 | 在 `BerserkerCatArena`：靠牆時被狂戰貓壓住不會被擠出場地（Boss 中心最多到 14.45 m）；貓爪連擊第一下打中後三下都扣血（翻滾照樣閃得過）、狂嵐旋斬照舊；簡單模式的墜月倒數 +0.5 秒、月巡被照到 2.0 秒才撲；F12「計時」頁目標 5:00–6:00、`[Balance]` 那一行列墜月、不列狂暴，從第二階段重試的那場也有紀錄；開發者模式下傳送門照樣列出狂戰貓，第一次打贏勝利畫面「首次擊敗獎勵：技能點 ×3」；照 `docs/playtest-checklist-berserker-cat.md` 在前景打 3 場；OIIA 貓、序章、休息區照舊 |
| 回饋 1 | 狂戰貓：第一次試玩回饋 | 在 `BerserkerCatArena`：開發者模式設定頁有「狂戰貓鈴聲音效（測試）」，預設關時刀柄鈴鐺不響、勾了才響；格擋與盾反是高頻的刀碰撞聲，盾前出現面向攻擊來源的雙圓（藍／金）稍微放大後淡出；砍狂戰貓輕 +3、重 +15，懲罰窗口內輕 +8、重 +30；揮刀判定結束後、翻滾無敵後、啃骨頭、中硬直、起身時按舉盾立刻舉盾，空中也能舉盾，揮刀前搖、擊飛、倒地躺著、被壓制不行；狂戰貓前搖 × 1.1、傷害 × 1.2、範圍 × 1.5（擲刃、回旋擲刃、墜月除外）；回旋擲刃被格擋時刀落地、Boss 進丟出，被盾反時刀飛回打中 Boss（24）並硬直 1 秒；OIIA 貓、序章、休息區照舊（但格擋回饋與舉盾規則一起變） |
| 回饋 2 | 狂戰貓：第二次試玩回饋 | 在 `BerserkerCatArena` 用 F3 指定墜月：三裂掀起的是不規則的岩石（約 3.49 m 高，Dec 3 起改回 4.65 m；三塊形狀不同），地上的影子與冷藍描邊跟著岩石的形狀，影子裡照樣躲得過墜月、影子外照樣被劈死；月巡約 5.2 秒；跳斬派生照舊；OIIA 貓、序章、休息區照舊 |
| 場景 | 狂戰貓：熔岩山頂（Dec 3） | Build Arena（或 Build Scenery）後在 `BerserkerCatArena` 按 Play：黑紅色的山頂、發光脈動的熔岩裂痕、四周是懸崖與雲海、邊上一叢叢的玄武岩柱、遠處的山（幾座山頂發紅光）；下雨、有雨聲，每 6–15 秒遠處天空劈一道閃電、場地閃一下、之後打雷；南側的岩台伸到 21 m；F3 指定墜月：升月時場地比以前更暗、地上與懸崖的熔岩痕跡熄掉、火星停噴，岩板約 4.65 m 高，劈下時三塊岩板炸碎（火光、火花、黑煙、碎石飛散落地），力竭後熔岩亮回來；走出邊緣掉下去：鏡頭移到懸崖上方停住、往下看著玩家消失，1.2 秒後扣 25% 最大血量，黑幕後出現在離邊緣 3 m 的地方、面向中心、1 秒無敵；血不夠就摔死，鏡頭停在懸崖上方、出現戰敗畫面；掉下去時 Boss 照常行動；墜月期間閃電變暗，力竭後恢復；OIIA 貓、序章、休息區照舊 |
| 入口 | 狂戰貓：傳送門解鎖（Dec 4） | 在 `Hub` 打開傳送門：清單依序是 OIIA 貓、狂戰貓、大樹守衛（不用開發者模式）；沒擊敗過 OIIA 貓時狂戰貓那一列是灰色、名稱也是灰的、沒有鎖與鎖鏈、選不到；擊敗 OIIA 貓後再打開，狂戰貓變成一般的列、可以出發；大樹守衛照 T34（血紅、鎖鏈、完成任務後碎裂）；說明文字在第三列下面、不重疊 |
| 回饋 3 | 狂戰貓：1.1.1 試玩回饋 | 在 `BerserkerCatArena`：出招預兆回到試玩回饋 1 之前的長度（× 1.0）；普通格擋斜砍失衡 +3、上斬 +6（盾反照舊 +17.5、+35）；自然打鬥很少出現斜砍 → 反手斬 → 斜砍 → 反手斬的循環，反手斬之後扛在左上時有時直接收刀，架刀（放刀前反光）之後一定接快速斜砍；玩家貼著 Boss（0.9 m 內）時 Boss 不走路，踱步改成往左或往右快速墊一步（約 2.7 m，塵土、腳步聲）後出招，連段之間的喘息站一半、墊步、再站一半後出招；第二階段約 3 成墊步改成往後墊 2.7 m 後接後撤劍氣（白光、從 Boss 身前朝玩家的長方形）；F12「Boss」頁有「格擋倍率」；OIIA 貓、序章、休息區照舊 |
| 回饋 4 | 朋友試玩回饋：格擋、刀長、預兆（Dec 18） | 在 `BerserkerCatArena`／`BossArena`：按住舉盾擋下的攻擊不直接扣血、變成內傷（耐力照扣，扣光破防 1.5 秒）；攻擊前 0.25 秒內按舉盾就盾反，放開又連按（0.4 秒內）判定變短；被正面的小／中／大攻擊打中後血條 0.12 秒後才掉，這之前按舉盾就不掉血、出現藍圈與格擋聲、不硬直不倒地；倒地到起身前半段打不到；刀砍得到比以前遠的距離；狂戰貓前搖明顯變長、墊步看得出是移動、怒吼 3.6 m 跑得出去、擲刃出手後地上白線消失；OIIA 貓的龍捲風 3 秒就散、比較慢；紅色預兆聲與哈氣聲變小；F12「刀盾狗」頁有新的格擋欄位 |
| 內傷 | 內傷系統與「畫面與鏡頭」設定頁（Dec 22） | 在任一場 Boss 戰：普通格擋不掉血，血條右端出現等於原傷害的深紅色半透明一截；再擋會變長；盾反一次縮短 10% 最大血量；之後被打中時，深紅那一截加上這一下的傷害一起扣掉；深紅那一截最長蓋滿目前血量；啃骨頭先縮短深紅那一截，消完才回血，滿血但有內傷也能啃；怒吼推開不引爆。ESC → 設定 → 畫面與鏡頭（標題畫面也有）：靈敏度、鏡頭震動、上下反轉立刻生效、重開還在；打包版的顯示模式與解析度按了就換、重開還在 |
| 投擲 | 獎勵改版、投擲物、靶場（Dec 4） | 在 `Hub`：營火技能樹只有一格「投擲物」，說明裡的鍵是目前裝置的（Q／RT），1 點學會後鐵匠鋪多出投擲物欄（沒學時被捕捉的 OIIA 下方寫要先學技能）；穿上被捕捉的 OIIA 後左下出現投擲物 HUD；按 Q 丟出躺平旋轉的 OIIA，打到稻草人或箭靶爆炸、跳 40、靶晃一下，撞到樹、柵欄或飛遠也爆炸（沒有傷害、不跳數字）；3 次、冷卻 5 秒，休息區丟完 10 秒補滿；稻草人、箭靶、稻草捆、柵欄、燈籠柱都擋得住人；中鍵鎖定離畫面中心最近的稻草人或箭靶（出現鎖定菱形）；在 BossArena／BerserkerCatArena／序章：每場 3 次、不補滿，打中 Boss 40 傷害、失衡 +6、硬直 1 秒打斷招式（大迴旋、墜月、萬根齊發、頭暈中不硬直）；OIIA 貓首通獎勵是被捕捉的 OIIA、任務獎勵是技能點 ×1；改鍵頁有「投擲」 |
| 拍照 | 營火的拍照模式（Dec 4） | 在 `Hub` 對營火按 E 坐好後，右下角出現「拍照模式」按鈕與按鍵圖示（鍵鼠 T、手把 View，換裝置時跟著換）；按 T（或點按鈕、按 View）進入：營火面板藏起來、左上角出現按鍵說明、鏡頭是營火的視角、相機移動是停止的（推搖桿、動滑鼠鏡頭不動，說明裡移動那幾列是淡的）；按 R／A 啟用後（那一列變「停止相機移動」、游標鎖住）WASD／左搖桿水平移動、Ctrl/Space／LT/RT 升降、滑鼠／右搖桿轉視角、滾輪／十字鍵上下放大縮小，走不出營火周圍 8 m、鑽不到地下；1／LB 回營火視角、2／RB 是標題畫面的角度；F／X 村長消失再出現；E／Y 藏起按鍵說明後畫面沒有 UI；Esc／B／Start 離開：回到營火面板（不會關掉營火、不會開 ESC 選單）、村長出現，再按一次 Esc 才離開營火；改鍵頁沒有拍照模式的鍵；其他站點、Boss 戰照舊 |
| 墜月 | 狂戰貓：墜月演出改版（Dec 4、Dec 25） | 在 `BerserkerCatArena` 用 F3 指定墜月：三裂掀起三塊刻著藍色碑文的石碑；刀擲上天拖著紅色螺旋，到頂時綻開成月亮、天空捲起雲渦，鏡頭自己轉向場地中央；月亮分三拍變大，每拍一聲鐘，第三聲時月亮睜開貓眼，膨脹中照樣會被撲（黑暗中看得到兩點紅色貓眼）；第三聲後安靜一瞬間，狂戰貓躍到月亮前面舉刀 → 一刀斬開 → 外殼炸碎、白熱的核心墜到場地中央 → 縮成亮點（慢動作）→ 爆炸（全速）；石碑被衝擊波碰到才炸碎；躲在石碑影子裡（碑文變亮）被推到場地邊緣、倒地、不扣血；站在空地上的灰飛煙滅，約 2 秒後出「月落」畫面（從第二階段重試照舊）；爆炸後狂戰貓從天上摔回中央、暈眩 5 秒；膨脹中轉動視角時鏡頭不會搶；OIIA 貓、序章、休息區照舊 |
| 招式 | 狂戰貓：新招與接招（Dec 25） | 在 `BerserkerCatArena` 用 F3 逐招：拖刀衝斬（遠）刀尖拖地冒火花衝過來、煞住後斜撩，煞住時側移躲得過；突刺（中）刀刃反光後直線刺出，側移躲得過；肩撞（近）撞完立刻接一刀；躍肩劈（刀扛左肩）比快速斜砍慢半拍、劈進地面；十字月牙（二階段）兩道劍氣在玩家腳下交叉，連擋兩次；瞬身背斬（二階段）殘影消失、從背後橫掃，轉身才擋得到；十字月牙地上兩道一亮一暗，亮的先來，出手後暗的那道亮起來；刀炸開成血月刃之後，刀光與劍氣變成黑紅色的血月、刃口是白的，第一階段照舊是白色月牙；都是白光、可格擋可盾反；自然打鬥：起手不再都是斜砍，接招有快有慢，踱步時換拿刀的樣子，落地後使勁兩次才拔出刀，連段停下來照樣有時間反擊；F12 能調這些招與接招節奏；墜月、轉階段、OIIA 貓、序章、休息區照舊 |
| OIIA 招式 | OIIA 貓：連招與新招（Dec 26） | 在 `BossArena` 用 F3 逐招：甩尾橫掃（站在背後會被尾巴掃到）、頭槌（直線衝，側移躲得過）、吐毛球（乾嘔三下；盾反把毛球打回去，貓扣 30 並硬直）、炸毛後跳（跳開後一定接下一招）、陀螺連爪（二階段，腳下一圈一圈逼近）、殘影爪（二階段，衝過去後紫色殘影從貓那邊撲回來）；都是白光、可擋可盾反；自然打鬥：前三招照舊是衝撞 → 連拍 → 落雷（貼著時先後跳），第一階段一輪 1–2 招、第二階段 2–4 招、狂暴 3–5 招，接招有快有慢，一輪之間壓低身體繞著走，最後一招之後照樣有時間打一套；一輪轉兩次以上會自己轉暈；F12 能調連招與新招；轉階段、大迴旋、狂戰貓、大樹守衛照舊 |
| 龍捲風 | OIIA 貓：龍捲風的外觀（Dec 26） | 在 `BossArena` 第二階段用 F3 指定龍捲風：塵土往貓腳邊吸、灰黑與紅色的風帶從地面一圈圈爬上來 → 往外一脹開始追人，頂端落在後面、碎石落葉繞著飛，風帶中間看得到貓；站在腳邊尖浪以內每 0.5 秒扣 10，每次扣血有一圈紅光往上跑；結束時從下往上解開、碎石掉一地；被投擲物打斷、頭暈、進大迴旋、打贏時都不殘留；傷害、範圍、時間照舊 |
| 大迴旋 | OIIA 貓：大迴旋重做（Dec 26） | 在 `BossArena` 打到 400：貓突然停住盯著玩家 → 轉著升空，天空捲成紅色漩渦、鏡頭拉遠，三個藍圈跟著法陣轉 → 大字 O、I、I 一拍一個，每拍開頭有一個圈當場碎掉、變成紅色地面，留下的藍圈亮起光牆與光柱（踏進去光柱收掉），拍子結束時站在圈外扣 10、拍子中間不會扣血；從碎掉的圈跑到隔壁還有餘裕；第三拍只剩一個圈 → 聲音全停 → 大字 A、貓像鑽頭砸下來，衝擊波掃到場邊：圈裡有護罩擋著，圈外扣 60 並擊飛，翻滾閃得過、跳躍與舉盾沒用；完全不躲扣 90、滿血不會死 → 貓晃幾圈坐倒頭暈 3 秒 → 狂暴，天上留著淡淡的漩渦，貓倒下才散；站在場邊也跑得到圈；大招途中打贏、倒下、重試都收得乾淨；簡單模式每拍多 0.15 秒；F12 能調；狂戰貓、大樹守衛、序章照舊 |
| 文本 | 遊戲文字搬到 JSON（Dec 8） | Tools > Text > Validate 沒有錯誤；在 Title、Hub、BossArena、Prologue、BerserkerCatArena 按 Play，畫面上沒有 `[key]`、Console 沒有 `[GameText]` 警告；改 `Assets/Text/zh_tw/*.json` 的一個字（例如 `ui_pause.resume_label`）不重跑 Builder 就反映在 ESC 選單；Inspector 的 LocText 欄位改字會寫回 JSON；F12 面板、F1–F11 訊息、架式選招面板的文字照舊 |
| 引導 | 功能引導（Dec 11） | 在 `Hub` 用一個接了「轉暈那隻小笨貓！」、已經打贏 OIIA 貓的存檔：回報任務、關掉對話後，地上出現一排往營火流動的黃色光點；走到營火的互動範圍內光點消失；坐下後「技能樹」頁籤右上角有黃色「!」，點了消失，「投擲物」節點也有「!」，點了消失；離開營火後光點改流向鐵匠鋪，打開鐵匠鋪時光點結束；「被捕捉的 OIIA」右上角是黃色「!」（不是「新」），點了「!」消失；另一次在回報後直接走傳送門或重進休息區：光點不再出現，沒點過的「!」還在；已經回報過任務的舊存檔沒有引導；其他站點、Boss 戰照舊 |
| 音效 | 音效 ID 對照表（Dec 9） | Tools > Audio > Validate 只有兩首戰鬥音樂沒有檔案的警告；Tools > Audio > Sound Table 列出 103 個音效 ID，可以篩選、搜尋、試聽、看用在哪裡；資產欄位（例如 CombatFeedback 的 cue、PauseMenuData 的試聽音）是音效 ID 下拉選單；`Assets/Audio` 沒有 `Placeholder` 資料夾，音檔在 `Sfx/`、`Music/`、`Ambient/` 底下；在 Hub、BossArena、Prologue、BerserkerCatArena 按 Play：揮刀、命中、格擋、盾反、預兆、Boss 招式、鈴鐺（開了測試開關時）、雷、雨、營火、鳥叫、風、序章音樂都照舊（聲音與音量沒變），Console 沒有 `[Sound]` 找不到 ID 的警告；Timeline 視窗打開 `Timelines/Intro.playable`，音效軌是 Sound Cue 片段，編輯模式拖動時間軸聽得到；OIIA 貓、序章、休息區照舊 |


## Skill 使用規則
- 打擊感、受擊回饋、畫面震動：參考 game-feel
- Boss AI、狀態機：參考 game-ai
- 鏡頭：參考 camera-systems
- 光效、後處理：參考 urp-postprocessing
- skill 建議與 docs/boss-oiia.md 衝突時，以企劃書為準

/** @OnlyCurrentDoc */
// Update only the five existing bug descriptions, preserving responses and question IDs.
function updateDescriptions() {
  const f = FormApp.getActiveForm();
  if (!f || f.getId() !== '1rxGDs9eEx0IJm2yYI6j8Nqxh-YybyJ2r93IAUSA_cIo') throw Error('Wrong form');
  const previous = [
    '어떤 문제가 발생했나요? 예상한 결과와 실제 현상을 알려주세요.',
    'What happened? What did you expect instead?',
    '何が起きましたか？ 期待した動作と実際の動作を教えてください。',
    '发生了什么问题？请说明预期结果和实际情况。',
    '發生了什麼問題？請說明預期結果和實際情況。',
  ];
  const titles = [
    '어떤 문제가 발생했나요? 당시 상황을 자유롭게 작성해 주세요.',
    'What went wrong? Feel free to describe what was happening at the time.',
    'どのような問題が起きましたか？当時の状況を自由にお書きください。',
    '遇到了什么问题？请自由描述当时的情况。',
    '遇到了什麼問題？請自由描述當時的情況。',
  ];
  const questions = f.getItems(FormApp.ItemType.PARAGRAPH_TEXT);
  if (questions.length !== titles.length || questions.some((q,i) =>
      ![previous[i], titles[i]].includes(q.getTitle()))) throw Error('Unexpected description questions');
  questions.forEach((q,i) => {
    if (q.getTitle() !== titles[i]) q.setTitle(titles[i]);
  });
  const saved = f.getItems(FormApp.ItemType.PARAGRAPH_TEXT);
  if (saved.length !== titles.length || saved.some((q,i) => q.getTitle() !== titles[i]))
    throw Error('Check saved titles');
  console.log('Verified five localized descriptions');
}

// Move editor-created uploads to the end of each language and retire only matching URL fields.
function buildReport() {
  const lock = LockService.getScriptLock();
  lock.waitLock(5000);
  try {
    const f = FormApp.getActiveForm();
    if (!f || f.getId() !== '1rxGDs9eEx0IJm2yYI6j8Nqxh-YybyJ2r93IAUSA_cIo')
      throw Error('Wrong form');
    if (f.getResponses().length) throw Error('Responses exist. No changes made.');
    const data = [
      ['한국어','버그 제보','어디에서 발생했나요?',
       '타이틀 화면|튜토리얼|메인 홀|그랜드 홀|슬라임 복도 / 보스방|드래곤 복도 / 보스방|그림자 복도 / 보스방|마왕 복도 / 보스방|기타',
       '버그 유형','게임 실행 / 강제 종료|진행 불가|이동 / 충돌|전투 / 스킬|몬스터 / 보스 행동|아이템 / 유물|NPC / 대화|UI / 조작|세이브 / 로드|그래픽 / 사운드|성능 / 프레임 저하|번역 / 오탈자|기타',
       '어떤 문제가 발생했나요? 당시 상황을 자유롭게 작성해 주세요.',
       '지금까지 몇 번 발생했나요?','1회|2~4회|5~9회|10회 이상|기억나지 않음',
       '스크린샷 또는 영상 링크 (개인정보는 가려 주세요)','이메일 (추가 확인을 위한 연락에만 사용)'],
      ['English','Report a Bug','Where did it happen?',
       'Title screen|Tutorial|Main Hall|Grand Hall|Slime corridor / boss room|Dragon corridor / boss room|Shadow corridor / boss room|Demon King corridor / boss room|Other',
       'Bug type','Launch / crash|Progress blocked|Movement / collision|Combat / skills|Monster / boss behavior|Items / relics|NPCs / dialogue|UI / controls|Save / load|Graphics / audio|Performance / frame drops|Translation / typos|Other',
       'What went wrong? Feel free to describe what was happening at the time.',
       'How many times has this happened?','Once|2–4 times|5–9 times|10 or more times|Not sure',
       'Screenshot or video link (hide personal details)','Email (only for follow-up about this report)'],
      ['日本語','不具合報告','どこで発生しましたか？',
       'タイトル画面|チュートリアル|メインホール|グランドホール|スライムの回廊・ボス部屋|ドラゴンの回廊・ボス部屋|影の回廊・ボス部屋|魔王の回廊・ボス部屋|その他',
       '不具合の種類','起動・強制終了|進行不能|移動・衝突|戦闘・スキル|モンスター・ボスの挙動|アイテム・遺物|NPC・会話|UI・操作|セーブ・ロード|映像・音声|動作の遅延・フレーム落ち|翻訳・誤字|その他',
       'どのような問題が起きましたか？当時の状況を自由にお書きください。',
       'これまでに何回発生しましたか？','1回|2～4回|5～9回|10回以上|覚えていない',
       '画像・動画のリンク（個人情報は隠してください）','メールアドレス（追加確認の連絡にのみ使用）'],
      ['简体中文','反馈问题','问题发生在哪里？',
       '标题画面|新手教程|主大厅|大殿|史莱姆走廊 / 首领房|巨龙走廊 / 首领房|暗影走廊 / 首领房|魔王走廊 / 首领房|其他',
       '问题类型','启动 / 闪退|无法继续游戏|移动 / 碰撞|战斗 / 技能|怪物 / 首领行为|物品 / 遗物|NPC / 对话|界面 / 操作|存档 / 读档|画面 / 音效|性能 / 掉帧|翻译 / 错别字|其他',
       '遇到了什么问题？请自由描述当时的情况。',
       '到目前为止发生了多少次？','1次|2～4次|5～9次|10次及以上|记不清',
       '截图或视频链接（请遮挡个人信息）','电子邮箱（仅用于跟进此问题）'],
      ['繁體中文','回報問題','問題發生在哪裡？',
       '標題畫面|新手教學|主大廳|大殿|史萊姆走廊 / 首領房|巨龍走廊 / 首領房|暗影走廊 / 首領房|魔王走廊 / 首領房|其他',
       '問題類型','啟動 / 閃退|無法繼續遊戲|移動 / 碰撞|戰鬥 / 技能|怪物 / 首領行為|物品 / 遺物|NPC / 對話|介面 / 操作|存檔 / 讀檔|畫面 / 音效|效能 / 掉幀|翻譯 / 錯字|其他',
       '遇到了什麼問題？請自由描述當時的情況。',
       '到目前為止發生了幾次？','1次|2～4次|5～9次|10次以上|不記得',
       '截圖或影片連結（請遮住個人資訊）','電子郵件（僅用於後續確認此問題）']
    ];
    const T = FormApp.ItemType;
    const labels = ['스크린샷·영상 (선택)', 'Screenshot or video (optional)', 'スクリーンショット・動画（任意）', '截图或视频（选填）', '截圖或影片（選填）'];
    const items = f.getItems();
    const uploads = items.filter(x => x.getType() === T.FILE_UPLOAD);
    const other = items.filter(x => x.getType() !== T.FILE_UPLOAD);
    if (uploads.length !== 5 || other[0].getType() !== T.MULTIPLE_CHOICE || other[1].getType() !== T.TEXT)
      throw Error('Check uploads: ' + items.map(x => x.getType()).join(','));
    const links = [];
    let n = 2;
    function expect(type, title) {
      const x = other[n++];
      if (!x || x.getType() !== type || x.getTitle() !== title) throw Error('Check question ' + n + ': ' + title);
      return x;
    }
    const emails = data.map(([lang,title,where,,type,,what,frequency,,url,email]) => {
      expect(T.PAGE_BREAK, lang + ' · ' + title);
      expect(T.MULTIPLE_CHOICE, where);
      expect(T.MULTIPLE_CHOICE, type);
      expect(T.PARAGRAPH_TEXT, what);
      expect(T.MULTIPLE_CHOICE, frequency);
      if (other[n].getTitle() === url) links.push(expect(T.TEXT, url));
      return expect(T.TEXT, email);
    });
    if (n !== other.length || !uploads.every(x => labels.includes(x.getTitle()))) throw Error('Unexpected layout');
    // Keep the original upload order even on a retry after a partial move.
    for (let i = 4; i >= 0; i--) {
      const current = f.getItems();
      const from = current.findIndex(x => x.getId() === uploads[i].getId());
      const email = current.findIndex(x => x.getId() === emails[i].getId());
      if (from < 0 || email < 0) throw Error('Form changed');
      if (current[from].getTitle() !== labels[i]) current[from].setTitle(labels[i]);
      if (from !== email + 1) f.moveItem(from, from < email ? email : email + 1);
    }
    if (f.getResponses().length) throw Error('Responses exist; keeping links.');
    links.reverse().forEach(x => f.deleteItem(x));
    const result = f.getItems();
    if (result.length !== 37 || !labels.every((label,i) => {
      const x = result[8 + 7*i];
      return x.getType() === T.FILE_UPLOAD && x.getTitle() === label && result[7 + 7*i].getId() === emails[i].getId();
    })) throw Error('Check final layout');
    console.log('Verified five final uploads: ' + result.filter(x => x.getType() === T.FILE_UPLOAD).map(x => x.getTitle()).join(', '));
  } finally {
    lock.releaseLock();
  }
}

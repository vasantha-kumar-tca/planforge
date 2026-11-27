// What the characters say and feel when you pick them up, drop them and they decide whether to
// fight back. Pure text: the behaviour lives in views/floor.js.

const catProtests = ['MRROW!! Unhand me! 😾', '*wiggles furiously* 🐾', 'Put the cat DOWN! 💢', '*air biscuits of rage* 😤', 'I am liquid, let me go! 🐱', '*indignant chirp* 😠'];

export const dragLines = {
  person: {
    protests: ['Hey! Put me down!! 😤', 'Whoa—unhand me! 🙈', 'I have legs, you know! 😠', 'Not the collar!! 😖', 'I was comfy there! 🥺', 'Help! Giant cursor! 😱', "Stoppp I'm ticklish! 😆", 'Nooo, my coffee! ☕'],
    escalations: ['Seriously, let go!! 💢', 'I will report this to HR! 📝', '*flails indignantly* 😤', 'Okay that is HIGH up! 😵'],
    dropPouts: ['Hmph! Fine. 😤', 'My hair is ruined! 😒', 'Rude! …okay this spot is nice.', "You can't just move people! 😠", '*dusts off sleeves* 💢'],
    fightBack: ['Nope! Going back! 😤', "You're not the boss of me! 🏃", 'Nice try! Heading back! 😠', 'I liked my old spot better! 💨'],
    surrender: ['Okay, okay, YOU WIN! 🏳️', 'Fine!! I will stay here! 😤', 'Mercy! Staying put! 🫠'],
    dragEmotes: ['💢', '💦', '😤', '😵'],
  },
  cat: {
    protests: catProtests,
    escalations: catProtests, // cats have no separate escalation: they just keep protesting
    dropPouts: ['*aggressively grooms paw* 😾', '*huffs and turns away* 💢', 'I meant to go here anyway. 🐱', '*dramatic glare* 😒'],
    fightBack: ['*trots right back* 🐾', 'Nice try, human. 😼', '*defiant tail flick* 🐈'],
    surrender: ['*flops dramatically* Fine. 🐱', '*grumpy loaf* You win. 😾', 'Only staying for the sunbeam. ☀️'],
    dragEmotes: ['💢', '🐾', '😾', '💦'],
  },
};

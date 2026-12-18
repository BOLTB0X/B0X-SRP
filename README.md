

# B0X-SRP — Custom Render Pipeline & Character Animation( ~ ing)


![마음이 중요](https://i1.ruliweb.com/ori/22/04/22/180511152a2506f0d.gif)

---

## Development Environment

- **Engine**: Unity 6.3 (6000.6.3f1)
- **Languages**: `C#` / `HLSL`
- **Rendering**: Custom Scriptable Render Pipeline (B0X-SRP)
- **Graphics Features**: Custom camera rendering, lighting, cascaded shadows, GPU-instanced grass
- **Animation**: Animator Controller, character movement, climbing, hand IK

---


## Custom Unity Render Pipeline

<div align="center">
  <img src="./DemoGIF/default_cur.gif" width="500" style="border:1px solid #ddd; border-radius:4px;" />
  <br>
</div>

---

## Character Animation


<div align="center">

  

  https://github.com/user-attachments/assets/c50c6c5f-1618-45eb-b367-3fcc00aa3b35

  <p><strong>Locomotion & Basic Actions — Walk, Run, Jump, Sit</strong></p>
  
  <br/>


  https://github.com/user-attachments/assets/5bbdd333-368e-4a09-9d71-df40dbfdb160

  <p><strong>Climbing & Wall Interaction — Grab, Climb, Mantle, Wall Jump</strong></p>

  <br/>

  https://github.com/user-attachments/assets/ceec5e3b-0fde-43e0-8f93-ba7afe70fdfa
  <p><strong>Animation Profiling — Animator Performance</strong></p>


  https://github.com/user-attachments/assets/31b74198-68ed-4b8e-aacf-e8297e80bf54
  <p><strong>Combat</strong></p>



</div>

<details>
<summary> Walk, Run, Sit down </summary>

<div align="center">

  | <img src="./DemoGIF/Walk.gif" width="220"> | <img src="./DemoGIF/Run.gif" width="220"> | <img src="./DemoGIF/Sit.gif" width="220"> |
  | :---: | :---: | :---: |
  | **Walk** | **Run** | **Sit down** |

</div>
</details>

<details>
<summary> Jump </summary>

<div align="center">

  | <img src="./DemoGIF/Walk Jump.gif" width="220"> | <img src="./DemoGIF/Running Jump.gif" width="220"> |
  | :---: | :---: |
  | **Walking Jump** | **Running Jump** |

  | <img src="./DemoGIF/Jump01.gif" width="220"> | <img src="./DemoGIF/Jump02.gif" width="220"> |
  | :---: | :---: |
  | **Jump** | **Ride Jump** |

</div>

</details>


<details>
<summary> Pushing</summary>

<div align="center">

| <img src="./DemoGIF/Pushing01.gif" width="240"> | <img src="./DemoGIF/Pushing02.gif" width="240"> |
| :---: | :---: |
| **Pushing 1** | **Pushing 2** |

</div>

</details>


<details>
<summary> Climbing </summary>

<div align="center">

  | <img src="./DemoGIF/Climbing.gif" width="240"> | <img src="./DemoGIF/Climbing End.gif" width="240"> |
  | :---: | :---: |
  | **Climbing 1** | **Climbing 2** |

  <br/>

  | <img src="./DemoGIF/Climbing Left-Right.gif" width="240"> | <img src="./DemoGIF/Climbing-Jump.gif" width="240"> | 
  | :---: | :---: |
  | **Left Right** | **Jump** |

</div>

</details>

<details>
<summary> Combat </summary>

<div align="center">

  | <img src="./DemoGIF/펀치콤보피격.gif" width="240"> | <img src="./DemoGIF/킥피격.gif" width="240"> |
  | :---: | :---: |
  | **Punch** | **Kick** |

  <br/>

  | <img src="./DemoGIF/NPCpunch.gif" width="240"> | <img src="./DemoGIF/NPCkick.gif" width="240"> | 
  | :---: | :---: |
  | **NPC Punch** | **NPC Kick** |

</div>

</details>


---


## Reference

- [Catlike Coding Unity Tutorials](https://bitbucket.org/catlikecodingunitytutorials/workspace/overview)

- [NiloCat: UnityURP-MobileDrawMeshInstancedIndirectExample](https://github.com/ColinLeung-NiloCat/UnityURP-MobileDrawMeshInstancedIndirectExample)

- [Night Run Studio: 화염 생성: Unity 파티클 시스템 튜토리얼](https://www.youtube.com/watch?v=Oo6ktMZzzhg)

- [johnstejskal: How to create realistic smoke in Unity](https://johnstejskal.com/wp/how-to-create-realistic-smoke-in-unity/)

- [오늘코딩: 유니티 애니메이션 총정리 1편 - 기초 설명 및 구현](https://www.youtube.com/watch?v=Cru7ZVVgy28)

- [오늘코딩:유니티 애니메이션 총정리 2편 - 트랜지션과 파라미터 설명](https://www.youtube.com/watch?v=dLomdF5Z0DU)

- [daekyoulibrary: Charon 7 무기기본 3타 콤보 공격 구현하기](https://daekyoulibrary.tistory.com/entry/Charon-7-%EB%AC%B4%EA%B8%B0-%EA%B8%B0%EB%B3%B8-3%ED%83%80-%EC%BD%A4%EB%B3%B4-%EA%B3%B5%EA%B2%A9-%EA%B5%AC%ED%98%84%ED%95%98%EA%B8%B0-feat-%EC%83%81%ED%83%9C-%ED%8C%A8%ED%84%B4)

---

## Source

- [Mixamo](https://www.mixamo.com/#/)

- [Bonfire 3D Model Source - Sketchfab(ToxaGrom: Bonfire)](https://sketchfab.com/3d-models/bonfire-6f61e3ee52594ba0a416b2eb30d40efe)

- [Foliage texture Source - Rastertek(Tutorial 1:Foliage)](https://rastertek.com/tertut19.html)

- [Sand texture Source - Jooinn](https://jooinn.com/sand-texture-2.html)

- [Sand Material Source - Sketchfab(Batuhan13: Sand Material)](https://jooinn.com/sand-texture-2.html)

- [Fire texture Source - pngtre(Dynamic Fire Flame In Mid Moti With Glowing Heat Effect)](https://pngtree.com/freepng/dynamic-fire-flame-in-mid-moti-with-glowing-heat-effect_21122464.html)

- [Matthew Guz - hit effects](https://assetstore.unity.com/packages/vfx/particles/hit-effects-free-284613?locale=ko-KR&srsltid=AY6E9602IB3j5J8-3kBAmtqf7sdYIaJ7aJQHpDc6L2FSYEfPzv56vuQR)

- [효과음 Jump, Run, Walk, Hit](https://pixabay.com/ko/)

- [Smoke texture Source - johnstejskal: How to create realistic smoke in Unity](https://johnstejskal.com/wp/how-to-create-realistic-smoke-in-unity/)

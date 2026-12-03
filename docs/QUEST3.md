# Trying Pivot on a Meta Quest 3

There are two ways. Do **Route A** first if you have a Windows PC with a USB-C cable or
good Wi-Fi: nothing is built, you press Play in Unity and it runs in the headset. Use
**Route B** when you want the app installed on the headset itself, for example to present
without a PC.

Pivot has been run on a Quest 3 this way: Route B1, with the **Meta Quest** build profile.

The project is already set up for the Quest:

- **Quest build (Android):** OpenXR is on, with the Meta Quest feature and the Touch and
  Touch Plus controller profiles. The app is named *Pivot*, with package
  `com.pivot.datastructures`, ARM64, IL2CPP and Vulkan.
- **Windows:** the same controller profiles are enabled. OpenXR itself is left off by
  default, so the desktop version still opens without a headset.

---

## Before either route: put the headset in developer mode

You only do this once.

1. **Make a Meta developer account.**
   1. On a computer, sign in at the Meta developer site (search "Meta Quest developer
      dashboard") with the same Meta account the headset uses.
   2. Create an **organization**; any name will do.
   3. Meta asks you to verify the account, by phone number or a payment card. No payment is
      taken.
2. **Turn on Developer Mode.** On your phone, open the **Meta Horizon** app, then go to
   **Devices** → your Quest 3 → **Headset settings** → **Developer Mode**, and switch it
   on.
3. **Restart the headset.**

---

## Route A: play from the Unity Editor over Quest Link

You need a Windows PC that can run PC VR: a recent graphics card, and a USB 3 USB-C cable
or 5 GHz Wi-Fi.

1. **Install Meta Quest Link on the PC.**
   1. Download the **Meta Quest Link** app (also called Meta Horizon Link) from Meta's
      website and install it.
   2. Sign in, and add your Quest 3 when it asks.
2. **Make Link the OpenXR runtime.** In the Link app, go to **Settings → General**:
   1. Next to **OpenXR Runtime**, click **Set Meta Quest Link as active**.
   2. Switch on **Unknown sources**.
3. **Connect the headset.**
   - **With a cable:** plug the Quest 3 into the PC. In the headset, open **Quick
     Settings → Quest Link** and choose **Launch**.
   - **Wirelessly:** in the headset, open **Quick Settings → Quest Link**, turn on **Use
     Air Link**, pick the PC, and choose **Launch**. The headset and PC must be on the
     same network; 5 GHz Wi-Fi is best.

   You should now be in the grey Link home inside the headset.
4. **Open the project in Unity 6000.5.4f1.** Make sure the platform is Windows: **File →
   Build Profiles** should show *Windows* as active. If not, select it and click **Switch
   Platform**.
5. **Switch OpenXR on for Windows.**
   1. Go to **Edit → Project Settings → XR Plug-in Management**.
   2. On the tab with the monitor icon (Windows, Mac, Linux), tick **OpenXR**.
   3. Open **XR Plug-in Management → Project Validation**. If anything is listed, click
      **Fix All**.
6. **Press Play.** The lab opens in the headset at the title screen, and the hands appear
   where your controllers are.
7. **When you are done:** untick **OpenXR** on the Windows tab again. That way the desktop
   version opens normally when no headset is connected.

> Prefer not to touch the checkbox? Open `Assets/_Project/Settings/StartupConfig.asset`
> and set **Rig** to *Force Desktop* or *Force VR*. *Auto* picks the headset whenever an
> XR runtime is running.

---

## Route B: install the app on the headset

### B1. Build and install from Unity, in one go

1. **Check Android support is installed.** In **Unity Hub → Installs**, click the cog next
   to 6000.5.4f1 and choose **Add modules**. **Android Build Support** must be ticked,
   with **OpenJDK** and **Android SDK & NDK Tools**. On the PC this was set up on, they
   already are.
2. **Plug the Quest 3 into the PC** with a USB-C data cable. Put the headset on: a box asks
   **Allow USB debugging?** Tick **Always allow from this computer** and choose **Allow**.
3. **Open the project in Unity.**
4. **Switch to the Quest platform.**
   1. Go to **File → Build Profiles** and select the **Meta Quest** profile. It is saved in
      the project under `Assets/Settings/Build Profiles`.
   2. Click **Switch Platform**. The first switch takes several minutes.
   3. The Quest's OpenXR settings (Meta Quest feature, Touch controller profiles) are
      already on. You can check them under **Project Settings → XR Plug-in Management →
      OpenXR**, Android tab.

   > **If Unity offers to install Meta's XR SDK packages, say no.** That means
   > `com.meta.xr.sdk.all`, the MR Utility Kit, the Platform SDK and the XR Simulator. Pivot
   > runs on OpenXR and doesn't use them, and the XR Simulator version that comes with them
   > does not compile on this Unity version. With it, every build stops with "scripts have
   > compile errors".
5. **Pick the headset.** In the same window, open the **Run Device** list, click
   **Refresh**, and choose your Quest 3.
6. **Build and run.**
   1. Click **Build And Run**. Save the file as `Builds/Pivot.apk`; the `Builds` folder is
      ignored by git.
   2. Wait: the first build takes roughly 10 to 20 minutes, later ones are faster.
   3. When it finishes, Pivot starts inside the headset by itself.
7. **Afterwards:** switch the platform back to **Windows** in **Build Profiles** before
   running the desktop version or the tests.

### B2. Install an APK that is already built

If you already have `Pivot.apk` (built as above, or shared by a teammate):

1. Connect and allow USB debugging as in step 2 of B1.
2. Install it with **one** of these:
   - **Meta Quest Developer Hub** (free, from Meta): open it, select the headset, and drag
     `Pivot.apk` onto the **Apps** section.
   - **SideQuest** (free): connect, then drag the APK onto its window.
   - **The command line**, using the copy of `adb` that comes with Unity:

     ```powershell
     & "C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" install -r "Builds\Pivot.apk"
     ```

### Starting it later

In the headset, open the **App Library** and change the filter at the top right from
**All** to **Unknown Sources**. Pivot is there.

---

## Inside the headset

| Do this | To |
|---|---|
| Point a hand's ray and squeeze **Grip** | Press a button, or take hold of an item |
| Hold **Grip** on an item, point where it goes, let go | Drag and drop (By hand mode) |
| **Left stick** | Move |
| **Right stick** left / right | Turn |
| **Right stick** forward, aim at the floor, release | Teleport |
| **A** (right) | Next step, or do the waiting move for me |
| **B** (right) | Next station |
| **X** (left) | Switch between Watch and By hand |
| **Y** (left) | Pin the hand menu open |
| **Menu** (left) | Back to the title |
| Turn your **left palm** towards your face | Show the hand menu |

A good first run:

1. On the title, choose a station card.
2. Press its orange **Demo** button and watch.
3. Press **X** to switch to By hand.
4. Press an operation and do the steps yourself.

---

## If something goes wrong

| Problem | Try |
|---|---|
| Route A: Play opens on the monitor, not in the headset | OpenXR is not ticked on the Windows tab, or Link is not the active OpenXR runtime (Link app → Settings → General). Make sure the headset is in the Link home before pressing Play. |
| Controllers do nothing | Check **Project Settings → XR Plug-in Management → OpenXR → Enabled Interaction Profiles** lists *Oculus Touch Controller Profile* (and *Meta Quest Touch Plus*). Run **Project Validation → Fix All**. |
| The headset is not in Unity's Run Device list | Re-plug the cable and accept **Allow USB debugging** in the headset. Use a data cable, not a charge-only one. Check Developer Mode is still on. |
| Build stops at once with "Error building Player because scripts have compile errors", and the Console shows errors in `com.meta.xr.simulator` | Meta's XR SDK packages were installed (see B1 step 4). Remove them: **Window → Package Manager → In Project**, select each `Meta XR ...` package, and click **Remove**. Or delete their `com.meta.xr...` lines from `Packages/manifest.json`. Wait for Unity to recompile, then build again. |
| Build fails mentioning the SDK, NDK or JDK | Re-add **Android Build Support** with **OpenJDK** and **SDK & NDK Tools** in Unity Hub (B1 step 1). |
| `INSTALL_FAILED_UPDATE_INCOMPATIBLE` when installing | Remove the old copy first: `adb uninstall com.pivot.datastructures`, then install again. |
| You can't find the app in the headset | App Library → filter → **Unknown Sources**. |
| The hand menu does not appear when you turn your palm | Press **Y** to pin it open. Turn the palm towards your face, not upwards. |
| The hands look offset from the controllers | Their position has not been fine-tuned per controller yet. It is a small adjustment in the scene. |

---

## Please note

Pivot has been run on a Quest 3 (Route B1), and the lab, the hand menu and by-hand mode
worked well. Two things are still open:

- **The readability pass** (plain-words instructions, two-column boards, the bin and tray
  icons) came after that run. It is checked on the desktop but not yet in the headset.
- **Performance** (frame time, draw calls) has not been measured on the Quest.

If something feels off in the headset, note what you were doing. Most fixes are a single
number in the scene (the hands' position, the palm angle) or a setting.

# PhonoCrate 0.58.0

Saves audio CDs on Windows 10 and 11 (64-bit) as FLAC, MP3 or both, with tags, covers and file names of your choice. The **DVD** tab backs up DVDs.

## Getting started

1. Download `PhonoCrate-…-Setup.exe` from the [release page](https://github.com/spoa-app/phonocrate/releases/latest) and start it. Administrator rights are not needed. If you prefer not to install anything, extract the ZIP file instead and double-click `PhonoCrate.exe`.
2. If Windows says “Windows protected your PC”, click **More info**, then **Run anyway**. The message appears because the program is not signed. The checksum (SHA-256) on the release page shows whether the download is genuine.
3. Set folders and formats under **Settings**. By default, FLAC and MP3 go to `PhonoCrate` in your music folder.
4. Insert an audio CD.

## Installing, updating, removing

Setup places PhonoCrate in `%LOCALAPPDATA%\Programs\PhonoCrate` for your Windows account, with an entry in the Start menu and, if you wish, on the desktop. Leave it there: in folders such as `C:\Program Files`, the built-in update cannot replace anything.

- **Updating by hand:** Start the Setup of the new version. It recognises the existing installation and replaces only the program. If PhonoCrate is still running, it offers to close it.
- **Used the ZIP file so far:** Setup finds that copy and offers to replace it. Shortcuts, autostart and settings move over, the old program files are removed, your own files in the folder stay. If it is under `C:\Program Files`, Windows asks once for administrator rights.
- **Removing:** In the Windows settings under Apps. Settings, collection and music stay.

## Language

The program is available in 48 languages: all 24 official languages of the EU plus Romansh, Swiss German, Norwegian, Ukrainian, Turkish, Arabic, Hebrew, Japanese, Afrikaans, Icelandic, Luxembourgish, Catalan, Welsh, Albanian, Serbian, Macedonian, Chinese (simplified), Korean, Hindi, Russian, Persian, Vietnamese, Indonesian and Filipino. In Arabic, Hebrew and Persian the windows run from right to left. The setup suggests the language of Windows, and you can choose another one there. Without the setup, the program follows Windows; if that language is not available, it uses English. You can change it under Settings, Output, at the very top. The program then restarts.

If a translation sounds wrong, you can improve it yourself: **Open language files** next to the language setting shows the folder for this, with a template of all texts and a short explanation. You can also add a new language there. This manual is available in English, German, French, Spanish, Italian, Portuguese and Maltese; in all other languages the English one opens. You will find it in the ZIP file and through Settings, Help and info, **Open manual**; the button shows it in the browser. “What is new?” is in German only. Placeholders such as `{titel}` and the folders “Alte Fassungen” (old versions) and “PhonoCrate-Protokolle” (logs) have the same names in every language, so that a collection still fits together after switching.

## Trying it without a CD

In the command prompt, in the program folder:

- `PhonoCrate.exe --demo` simulates a known CD.
- `PhonoCrate.exe --demo-unbekannt` simulates an unknown CD. Enter “Die Demoband” as the artist, for example.

The demo saves real files in the folder for ripped CDs and uses invented track data.

## What happens when you insert a CD

- **Clear match:** The program loads track data and cover, saves everything and ejects the CD. Then you can insert the next one. After ejecting, the last CD read stays on screen until you insert a new one. So you can fix things right away: change artist, album, CD number or titles or search the internet, then **Write tags**. This changes tags, file names and folder. While something is unsaved, the next CD waits. To turn this off: Settings, **Drive**.
- **No match, or no certain one:** Nothing is saved. The program plays a sound instead. Enter artist and/or album and press Enter. If an album is found that fits in number and length of tracks, the rest runs automatically. Otherwise choose the right edition from the list and click **Save**.
- **Barcode instead of a name:** Type the number below the barcode into the **Barcode** field and press Enter. A handheld scanner that works like a keyboard is fine too, even if the cursor is in the artist or album field. The search uses MusicBrainz. Not every CD has its barcode listed there; in that case search by name.
- **Scan the barcode:** **Scan** next to the field opens a window with two ways. **Webcam:** Hold the back of the case in front of it; the window closes as soon as the number is recognized. **Phone:** Scan the QR code with the camera app and take a photo of the barcode on the page that opens. The window stays open for the next CDs. You do not have to install anything, but PC and phone must be on the same Wi-Fi. If Windows Firewall asks, allow private networks. The pictures are evaluated only on your PC and are not saved.
- **Discogs as a second source:** If MusicBrainz finds nothing certain for a barcode or name, the program asks Discogs. You need a free account there and your own token: **Settings > Track data > Get token**, click “Generate new token” at Discogs and paste it in. You do not have to create an application there. Without a token or without the tick, Discogs stays off. Only album data comes from there, no covers. A link above the track list shows when the data is from Discogs.
- **Not found anywhere:** Enter the titles by hand and click **Save**. If MusicBrainz does not know the CD yet, **Add to MusicBrainz** appears: your browser opens with the details filled in, you check them and submit them there yourself with a free account. Please only original CDs you bought, no home-burned ones, no copies, and only details from the cover or the CD. First check whether the album is already there. If MusicBrainz is not answering, the window offers **Check again**. As soon as you change something, the **Release** line disappears. **Show matches again** brings it back, with your entries listed there as **My own details**. If the cover is missing, **Find cover** opens the Cover Art Archive and Google Images with your details. Or drag a picture from the browser or Explorer onto the cover area, **Ctrl+V** works too. **Crop** turns it into a square without borders; in the collection you find it in the large cover and under **Edit**.
- **Read errors:** The CD stays in the drive, and the affected track is marked in the track list and in the log. The album then appears in the **To complete** list. If the drive is stuck on a track for five minutes in total, reading goes on with the next one. **Eject** also works while reading and cancels it.
- **Copy protection:** From the year 2000 there were CDs with a deliberately wrong table of contents. The program reports them and does not read them. If a CD or DVD cannot be read, a separate window opens with the reason and the button **Eject**. It does not hold anything up and does not take the keyboard away from other programs. You can turn it off under Settings, Drive.
- **Hidden tracks:** Some CDs have music before the first song that no player shows. The program looks for it and saves it as track 0. Not every drive can read this part. If you deselect the track, it does not count as missing later.
- **Old CDs with pre-emphasis:** Some CDs, mostly from the eighties, have boosted treble that only CD players lower again. The program detects this and corrects it when saving. The comparison uses the unchanged data before that.
- **Music videos:** Some music CDs also contain videos. The program saves them next to the music, as the original, as MP4 or both. You can change the name first, and **Watch video** in the collection plays it. You choose this under Settings, Output. MP4 needs ffmpeg.

Under Settings, Drive, you can turn off automatic saving. There you can also choose to save unknown CDs without asking, so that you can tag them later.

When you insert a disc, the main window switches to the **CD** or **DVD** tab, as long as nothing is running or unsaved in the other one. You can turn this and the last two points off under Settings, Drive, as well.

## Many CDs in a row: batch mode

Tick **Batch mode** at the top of the main window. The program then reads every CD without asking and ejects it, even if something is unclear. When you turn it on, the tray opens if there is no CD in the drive. It stays on until you turn it off.

Unclear CDs are collected in the **To complete** list. The button appears as soon as there is something in it:

- **Artist and title are missing:** The music is already saved, for now under “Unknown Artist”. Click **Add track data**, search for the album and click **Write tags**. Files and folders then get the right names. You do not need the CD.
- **Uncertain tracks:** Clean the CD and insert it again. The program recognises it and reads only these tracks again.

Completed albums disappear by themselves. The list also works without batch mode and is stored as `nacharbeiten.json` next to the settings.

If the program cannot write, for example because the disk is full, the CD stays in the drive and the batch stops.

## Collection

The artists are on the left with their albums beside them, and the chosen album with its cover and tracks is on the right, or below in narrow windows. If several albums are selected, the tracks of all of them are listed on the right, one album below the other. The buttons at the bottom apply to the selected albums or, if you select tracks on the right, only to those. Everything that concerns the whole collection is under **More actions**: Import old music, Transfer to player, Compare duplicates, Add missing covers, Export list. Above the list you choose the order: **By artist**, **By album title** or **By year**.

Click an artist on the left to see only their albums, or **All artists** to see everything again. Above the list you can switch to **Composers**, for example for the Classical area. The program remembers this for each area. Albums without one are listed under **No composer**; enter it there under **Edit**, also for several albums at once. To see only the albums, choose **Albums** instead of **Artists and albums** at the top right. The collection opens the same way next time.

The collection is a window of its own with its own place in the taskbar. If you close the main window, the collection stays open and the music keeps playing. **More actions**, **Show main window** brings it back, and so does inserting a CD or DVD. The program ends when both windows are closed. You can change this under Settings, Output, with **Collection as its own window**. With **Open collection at startup** it is there right away. You open the **settings** here with the gear at the top right, as in the main window.

The **Collection** button shows all CDs in the collection folder. The search also finds parts of words in title, artist, album, genre and year. Several words narrow it down further, accents do not matter. You can also set a range of years and switch between **Albums** and **Single tracks**. The **All CDs** list below the search shows what is missing and on how many CDs. Choose an entry to see only those, **Select all** and **Edit** changes them in one go:

- **No cover:** There is no picture in the folder or in the music.
- **Incomplete:** Music files are missing.
- **Duplicates:** The same CD or the same album is stored more than once. You decide what happens to them, see below.
- **No year**, **No genre:** The album lacks this information.
- **No track data:** Artist and title are still missing.
- **Uncertain reads:** At least one track could not be read reliably or differs from all known copies.
- **Lossy:** These albums exist only as MP3 or in a similar format.
- **Low quality:** At least one track is compressed so much that you can hear it.

Every album and every track shows its quality, from **confirmed original** (others have read the same data from the same CD) through **lossless**, **very good** and **good** to **low**, along with format and bit rate. Hover over an album to see it for each track. The program reads the technical details of the file for this: it cannot tell whether a FLAC file was once an MP3. Only a confirmed original has a certain origin.

The window can stay open while ripping. It only shows CDs that this program has saved or imported, because it recognises them by their `cd-info.json`.

Everything is kept in an SQLite database, `sammlung.db` next to the settings. You choose another folder in the Setup or under Settings, Output; an existing database then moves along. Use a disk in this PC, not a network drive: if the connection drops, the database can be damaged. You can open it with programs such as DB Browser for SQLite, but do not change it: what counts are the `cd-info.json` files in the album folders. If you delete the database, the program rebuilds it at the next start.

If the collection folder cannot be reached, for example because the NAS is off, the collection shows the last known state.

**Export list** saves the whole collection or the current search result as a PDF for printing and sending, or as a table (CSV) for Excel. You choose whether it holds only the albums or all tracks too, and whether the quality is included. The folders are included only if you tick the box: they reveal where your music is stored, so leave them out when you pass the list on.

**Find cover:** If the cover is missing, **Find cover** and **Choose picture from PC** appear next to the selected album. The search shows covers from the Internet for the artist and album, including different editions. If it finds nothing, shorten the title. The chosen picture goes into the folder and the music files, everything else stays as it is. If none fits, **Search images on Google** opens your browser with the artist and album. Right-click the image there, choose “Copy image” and click **Paste image** in the program or press Ctrl+V. You can also drag the image from the browser, or an image file, into the window. Images from the web may be protected by copyright.

**Unify spellings:** If an artist, album or title appears in the collection in different spellings, such as “AC-DC” and “ACDC”, the button **Spellings** above the list shows the number of suggestions. There you see the spellings with the cover and the number of albums. One click sets the right one, or you type another, for example “AC/DC”. When in doubt, go by the cover. **Look it up online** asks MusicBrainz and Wikidata. The program then unifies all albums in the background, and the spelling also applies to new CDs and imported music. Under **Set** you change or delete it and undo the changes. How often the program looks for new differences is set under Settings, Track data, at **Check spellings**, including “Never”. On its own it only changes what you have set. Files and folders keep their names unless you tick **Rename files and folders by the pattern**. Typing errors such as “Alanis Morrisette” and the composer are checked too. In the main window and under **Edit**, the program already asks below the “Artist” field, for example, “Did you mean “Alanis Morissette”?”. For this it sends the name to MusicBrainz if that is switched on. Nothing changes unless you click **Apply**. If you change the album artist, tracks with the same name change along with it.

**Compilations:** Depending on the source, albums by several artists are listed under “Various”, “VA”, “Diverse” or similar. When ripping, importing and editing, the program always turns this into “Various Artists”, in the tags, in the folder name and in the collection. The artists of the individual tracks stay. Under Settings, Title data, you can turn off **Use one name for compilations** or enter a different name. The program does not change albums already in the collection by itself, it suggests them under **Spellings**.

**Folder:** The folder that holds the files is shown with the selected album. A click opens it.

**Albums with several CDs** appear in the list as one album, with the CDs separated on the right. If the files are named differently from your setting, a button next to the album renames them after a preview. For the whole collection, use **Align numbering** under **More actions**. Renaming runs in the background while you keep listening to music and reading CDs. You can cancel it: finished albums stay that way, the others are unchanged. If the drive disappears halfway, the program restores the album it was working on at the next start. Playlists follow along.

**Split CDs:** If the tracks of one CD are in the collection as two albums, such as 1 to 14 and 15 to 17, **Merge** turns them into one again. If the CDs of an album have slightly different titles, **Unify album titles** makes them match.

**Large cover:** Click the cover to see it large, with a link to search for the album on the internet. For single tracks, **Find cover** applies to one song.

**Add missing covers:** The cover is stored in every album folder as `cover.jpg` and `folder.jpg`, because players look for different names. The button adds missing files to older albums and does not change existing ones. You can set the names under Settings, Cover. If a downloaded image is larger than 600 KB, the program takes the smaller version by itself.

**Duplicate CDs:** If you insert a CD that is already completely saved, you hear a warning sound and the program tells you where it is. It is not read again. If you want to read it again anyway, set “File already exists” to “Overwrite” in the settings.

## Comparing duplicates

**Compare duplicates** in the **Collection** window shows CDs, albums and songs that are stored more than once side by side, with folder, size, format and quality. Where there is a clear difference, there is a recommendation. Nothing is selected: you decide for each version whether it stays, moves or is deleted. One version always stays in the collection, and the program first checks that it is really there.

- **Move:** The version goes to a folder of your choice outside the collection.
- **Delete:** The files go to the recycle bin. On USB sticks they are gone for good. On network drives they may be gone for good, unless the NAS has its own recycle bin.

**Copies:** If an album is stored more than once, **Compare copies** next to it opens only its copies. **Accept recommendation** keeps the recommended copy and marks the others for tidying up: they go to the recycle bin, or are moved where there is none. Only **Tidy up** carries it out, after asking you. Below, the tracks of the copies are listed side by side as they really are in the folders, with length and quality. Differences and missing tracks are bold. In the list of all duplicates, **Compare tracks** shows them. What fits best is light green and has a check mark.

A song that is on an album and on a best-of does not count as a duplicate. To see such songs too, tick **Also show songs that are on several albums, for example on a best-of**. If you delete one there, that album is no longer complete; the program points this out. What was done is recorded under `PhonoCrate-Protokolle`.

## Classical music, film music and audiobooks

The program sorts albums into the areas **Music**, **Classical**, **Film music**, **Audiobooks**, **Nature sounds** and **Sounds & effects**. It goes by the genre, for CDs also by MusicBrainz, and counts M4B files as audiobooks. Everything stays in one collection, where you can show a single area. If the program gets it wrong, change the **Area** in the main window or under **Edit**, also for several albums at once. If you choose the area yourself, the program also fills in the matching genre, for example “Audiobook”. It then comes first, existing genres stay behind it, separated by a semicolon, and meaningless entries such as “misc” are dropped. If you change the area again, it disappears again. Under Settings, **Areas**, you choose for each area which genre that is and whether it is filled in. If the program detects the area by itself and the genre from the source does not match it, the matching one goes first: for a soundtrack, “Classical” becomes “Film music; Classical”.

**Genres as tags:** In the main window and under **Edit**, each genre is shown as a tag. Type and press Enter to add one, the ✕ removes it, and below are the most common genres in your collection to click. The first one is the main genre and is coloured; clicking another moves it to the front. In the collection, clicking a genre next to the cover shows all albums with it.

**Your own areas:** Under Settings, **Areas**, you create your own, for example for children's songs. You can rename, reorder and turn off every area except Music, and remove your own ones. With **Keywords** the program sorts albums by itself: they count in the genre and as whole words in the album title. A known genre takes precedence over the title, so a “Star Trek” soundtrack stays film music. What you set by hand always stays. If you remove an area, the program asks which other area its albums should go to. The files stay where they are.

**Own folders:** By default all areas share the same folders. Under Settings, **Areas**, you give each area its own, for example `Classical/{komponist}/{album}`. It is inside the collection. This applies to new albums. Existing ones move when you select them and save them under **Edit**; you see a preview first.

**Audiobooks** are imported like old music. M4B files stay unchanged and keep their chapters. If track numbers are missing, the order of the file names applies. Playlists filled by rules contain audiobooks only if you enter their genre. The field **Read by** holds the narrators, several separated by commas. It appears only for audiobooks, in the main window, under **Edit** and in the collection, and the search finds them. The artist stays the author. It is saved in its own field of the file (`NARRATOR`) and, if that is free, in the composer field, because some audiobook players only look there. If the narrator is missing for albums in the collection, **Look up narrators** helps, at the album or under **More actions** for all of them. Choose a suggestion from the internet or read the name from the large cover. Nothing is saved before the preview.

## Editing tags and covers

Select an album in the **Collection**, or several with Ctrl and Shift, and click **Edit**. This also works with single tracks if you switch to **Single tracks** at the top.

**Recognize by sound:** If track titles are missing or wrong, click **Recognize by sound** in the **Edit** window. The program listens to the first two minutes of each track and asks the AcoustID service. You see all suggestions, reliable ones are already ticked, and choose what to apply. If several tracks appear together on one album, it suggests the album too. As always, nothing is saved until after the preview. AcoustID requires every user to have their own free key, and the program asks for it the first time. The service usually does not know music you recorded yourself.

**Undo:** After a change, the **Undo** button appears at the bottom. It restores tags, file names, folders and covers of all albums in that change, even if there were many. This works for the last change and while the program is open.

**Without going through the collection:** Drag an album folder or its files from Explorer onto the main window or the collection. This also works with albums that are still in the folder for ripped CDs. The folder needs the file `cd-info.json`. If the folder is somewhere else entirely, for example on a stick, only tags and file names change and the folder keeps its name.

- **Fields for all:** Artist, album, year and genre apply to all selected albums. Where they differ, the field shows “‹keep›” and every album keeps its value. “‹clear›” removes year or genre. The drop-down list contains the values already in use.
- **Tracks:** In the list you change numbers, titles and artists one by one. **Fill in** sets one artist for all tracks in the list. If you change the artist of the album, tracks with the same artist follow, guests stay.
- **Merging several CDs:** Select them, give them all the same album name and tick **Number the CDs in this order**. The order in the list counts.
- **Cover:** A chosen image replaces the cover of all selected albums. For a single album, the program can search the Internet.
- **Renaming:** Files and folders are named by your pattern. Without the tick, only the tags change. If you have the same CD twice, the second one gets its own folder ending in “(2)”.

**Preview** shows every change with old and new values and old and new file names. Only **Save** writes them. Afterwards, a table of the changes is stored in the collection under `PhonoCrate-Protokolle`.

Album, year, genre, composer, area and cover always apply to a whole album, not to single tracks. The program leaves other tags, such as the comment, unchanged. Mp3tag is the tool for those.

## Listening to music

In the **Collection**, select albums or tracks and click **Play**. A double click works too. A double click on a track plays the album from there, and the current track is marked. The bar at the bottom shows what is playing, with pause, next, shuffle, repeat and volume.

- **Queue:** The button with the lines in the bar opens it. Drag albums or tracks into it with the mouse and rearrange them there, or use the buttons and the Alt key with the arrow keys.
- **Crossfade:** Set up to 12 seconds in the queue. When it is off, tracks follow without a gap, which is right for live albums and classical music.
- **Music display:** Above the bar in the collection, as two needles like on a tape deck, as bars across the pitches or as a waveform. Green is normal, orange loud, red close to the limit. A click on the heading collapses it.
- **Equalizer:** Also above the bar, collapsed and off at first. Ten sliders from 31 Hz to 16 kHz, ready-made presets such as **Boost bass** or **Classical**, and your own. Double-click a slider to set it to zero. With **Match the area** the preset changes by itself, for example for audiobooks. It only changes what you hear, never the files, and turns the volume down so that nothing clips. In the equalizer you choose 5, 10, 15 or 31 bands and can enter your own under **Frequencies**.
- **At the side instead of the bottom:** Under Settings, **View**, you place the display and the equalizer on the left or right, each on its own. If the window is too narrow, they stay at the bottom.
- **Make room:** A click on the heading collapses artists, albums, cover or tracks into a narrow strip, the next click brings them back. **Compact** leaves only albums and tracks, **Show everything** brings everything back.
- **See less:** In the settings under **View**, untick everything you do not need on the windows, or click **Only the essentials**. The functions stay, only the display disappears. You always see warnings and errors.
- **What comes next:** In the collection and in the queue, the current track is green and carries a ▶. The next one is light yellow (+1), the one after that darker yellow (+2), the third light orange (+3). Auto-DJ also picks the next three in advance as soon as it knows their tempo. If you move something, the order changes at once.
- **Auto-DJ:** The headphones button in the bar turns it on. It picks the track from the queue whose tempo fits best, adjusts the tempo by up to 8% without changing the pitch, and mixes both on the beat. After that the track returns to its own tempo. Anything you move yourself stays where it is. If no tempo fits or there is no clear beat, it simply crossfades. The first time, it works out the tempo in the background, which takes a few seconds per track. It does not change your music files, only the order of the queue.
- **Two decks:** The button with the two records in the bar opens them, for mixing yourself. Drag tracks from the collection or the queue onto deck A and deck B. When a track is first loaded, the program works out tempo, beat and waveform. At the top, both waveforms run one above the other: blue is the bass, grey the rest, full lines mark the start of each bar, short ticks the other beats. **In sync** takes over tempo and beat from the other deck, the pitch stays the same. By hand you can change the tempo by up to 16%, a double-click on the slider resets it. The crossfader moves between the decks, **Fade across** does it in 8 seconds. The decks and the normal player never play at the same time. Closing the window stops the music. There is no headphone cueing.
- **Without DJ mode:** If you want to see neither Auto-DJ nor decks, clear **Show DJ mode** in the settings under **View**.
- **Same loudness for all tracks:** The program measures each track the first time you listen and stores the result next to the settings. It does not change the music files. An album played in order keeps its quiet and loud passages.
- **Formats:** The program plays FLAC, MP3, OGG, Opus, WAV and AIFF by itself. For M4A, M4B, WMA and others it needs ffmpeg.

If the network drive drops out briefly, the current track usually keeps playing because it is already in memory.

## Playlists

In the **Collection** window, **Playlists** opens your lists. There are two kinds:

- **By hand:** Select albums or tracks and click **Add to playlist**. Change the order with **Move up** and **Move down**.
- **Fill by rules:** Enter genre, years or search words, for example rock from 1980 to 1989. The list then holds all matching tracks and picks up new ones by itself.

Each list is an M3U8 file in the `Playlists` folder of the collection. VLC and other players open it. **Play** plays it in PhonoCrate and **Open in another player** opens it in the default program of Windows. If you rename tracks or replace them with a better version, the program updates the lists.

**Transfer to player** takes the lists along and stores them on the player as `.m3u`, because that is the only ending Bluesound mentions. Have the player re-index afterwards. This has not been tried on a Bluesound Vault yet.

## Rip to A, collect in B

Under Settings, Output, there are two folders: **Save ripped CDs in** and **Collection folder**. If the second one is empty, both are the same folder. This lets you rip quickly to the local disk and keep the collection on the NAS.

If the folders differ, a button to **add ripped CDs** appears in the **Collection** window as soon as something is waiting. It shows a preview and copies the CDs into the collection with verification, checksums and log. The local files stay until you delete them yourself. The program warns about CDs you already have in both cases. Neither folder may be inside the other.

“Back up collection” and “Transfer to player” always start from the collection.

## Backing up DVDs

The **DVD** tab turns film DVDs into MP4 files and data DVDs into ISO files. When you insert a DVD, the program switches there and starts if “New DVDs are backed up immediately” is turned on. Target folder, formats and quality are under **Settings** there.

- The program detects copy-protected DVDs and reports them. It does not back them up, not even as an ISO or folder, because it would have to bypass the copy protection.
- Before backing up, use the check marks to choose which titles become MP4 or MKV, and give them your own file names if you like. Short titles are unticked at first. ISO and folder always contain the whole DVD. Automatic backups use the default.
- **Read DVD** starts the inserted DVD again, **Eject** opens the tray.
- If the drive does not respond while reading, you can **Cancel** or **Eject** at any time. If nothing comes from the disc for 60 seconds, the program stops by itself and gives the reason. You set the time in the DVD settings under “Advanced”.
- If the folder already exists or the DVD is already backed up, the setting decides. With **Ask** the program waits for your answer. You also reach the DVD settings through the gear icon.
- While a CD is being read or batch mode is on, DVD detection pauses. The other way round, CDs pause while a DVD is being backed up.
- MP4 has two extras, both of which you can switch off in the DVD settings. **Smooth motion** turns concerts and TV recordings into 50 instead of 25 frames per second, cinema films stay as they are. **Also keep the original sound** adds the DVD's own sound without loss next to the stereo track, including surround. You pick this second track in your player.
- MP4 needs ffmpeg, see below.

## Updates

Under Settings, **Updates**, you can see whether there is a new version and what changes. **Update** downloads it from GitHub, verifies the checksum and replaces `PhonoCrate.exe`. Settings and collection stay. The program checks at startup and then every six hours. As long as a new version is available, the gear and the **Updates** tab are coloured. It never installs anything by itself. The program runs only once: starting it a second time brings the open window to the front. After an update, **Restart now** appears at the top of the main window. If something is still running, the program waits until it is finished.

If a new version does not start, the previous one is next to it as `PhonoCrate.alt.exe`.

## Formerly “CD-Ripper”

Up to version 0.12.0 the program was called CD-Ripper. If the program file is still named `CD-Ripper.exe`, it becomes `PhonoCrate.exe` at the next start. Autostart and shortcuts on the desktop, in the Start menu and on the taskbar are adjusted. Create shortcuts in other places again.

From 0.15.0 the folders are called PhonoCrate too. At the first start, `%APPDATA%\CdRipper` and `%LOCALAPPDATA%\CdRipper` are renamed, and the settings move with them. A folder `CD-Ripper` in your music folder stays and is still used. If one of them is in use, it stays and the next start tries again. In the collection, `CD-Ripper-Protokolle` becomes `PhonoCrate-Protokolle`. Backups keep their file `cd-ripper-sicherung.json`. All other folders you chose yourself stay as they are.

## ffmpeg

The free program ffmpeg converts old music formats and DVD films. It is not needed for ripping CDs. It is not part of the package:

- If a suitable ffmpeg is already on the PC, the program finds and uses it. It looks next to `PhonoCrate.exe`, in the Windows search path, at winget, Chocolatey and Scoop and in the program folders. Reduced builds without the necessary formats are ignored.
- Otherwise one click downloads it (39 MB, just over 100 MB extracted): where it is missing, or under Settings, **Updates**. The source is the package [imageio-ffmpeg](https://pypi.org/project/imageio-ffmpeg/) with the Windows build by [gyan.dev](https://www.gyan.dev/ffmpeg/builds/). Checksum and start are verified before it replaces an older version. It is then stored in `%LOCALAPPDATA%\PhonoCrate\ffmpeg`.
- Under **Updates** you see its version and location and whether there is a newer version of the downloaded ffmpeg. The program does not change an ffmpeg installed elsewhere.

## Importing old music

Brings music from older folders, such as a Bluesound Vault or a backup disk, into your collection.

1. Open the **Collection** and click **More actions**, **Import old music**.
2. As the target, enter the folder of the new collection, for example `\\NAS\Music\Collection`. It must not be the same as an old folder. The program remembers it.
3. Enter one or more old folders, network paths included, and click **Create preview**. This only reads.
4. Go through the preview. The tick decides what is included. Hover over an album to see the old and new file names.
5. Click **Copy**.

What the preview means:

- **Ready:** All details are there. The album is copied, renamed and tagged. If something is missing, the program looks it up on the Internet. Existing details stay.
- **Duplicate:** The album is already in the collection, or in a better version in one of the old folders. FLAC comes before MP3, complete before incomplete. It is neither copied nor deleted. If MP3 is turned on in the settings, existing MP3 versions are included in addition to FLAC.
- **Better version:** The album is already there, but this one sounds better. The preview shows the quality of both versions and a recommendation, and the tick is set. Copying replaces only the better tracks; tags, file names and cover of the collection stay. The previous files go to the folder `PhonoCrate-Ersetzt` in the collection, sorted by date. You can empty it by hand.
- **Unclear:** Artist, album or titles are missing and could not be found. If you tick it anyway, the album is included and appears in the **To complete** list.

The **Ripped CDs** button enters the folder the program rips to. If you change the collection folder, enter the previous one here as an old folder. Checksums and logs of your ripped CDs then move along.

The old folders stay as they are unless you switch on **Delete source after copying**. Every copy is read again and compared with the original. Which file went where is recorded in the collection under `PhonoCrate-Protokolle`. If you cancel, finished albums are kept, and a new run continues with the rest.

**Delete source after copying** tidies up the old folders after copying. The box is always unticked at first. The program compares the music of every file with the copy once more by checksum, names the number, size and folders, and asks you. Converted files and anything that cannot be compared reliably stay. It never deletes on network drives. On hard disks the files go to the recycle bin; on USB sticks they are gone for good.

**Loose songs:** Files such as `Ace of Base - Cool Summer.mp3` that do not belong to a complete album go to `Ace of Base/Single Tracks`. If tags are missing, the program takes artist and title from the file name. If the tags name an album, it looks up the right track number at MusicBrainz and puts the song into the album folder. If the same song is already in the collection, it counts as a duplicate. Only songs whose artist or title cannot be determined remain unclear.

**Formats:**

| Old file | In the collection |
|---|---|
| FLAC, MP3 | unchanged |
| WAV, AIFF, ALAC, APE, WavPack, WMA Lossless | FLAC, verified bit by bit |
| DSF (DSD) | FLAC at 88.2 kHz and 24 bit |
| M4A, OGG, WMA | unchanged, or MP3 if you wish |
| M4B (audiobook) | unchanged, with chapters |
| AAC | M4A without re-encoding, or MP3 if you wish |
| Opus, Musepack | MP3 |

Keeping M4A, OGG and WMA sounds better, because every further conversion costs quality. The free ffmpeg does the converting. If it is missing, a download button appears. The K-Lite Codec Pack does not replace ffmpeg: it is meant for playback. Both work side by side. Copy-protected files (M4P) and rare formats such as DFF are only counted in the preview.

For complete FLAC copies, the program recognises the CD by its track lengths. If you insert it later, it knows that you already have it. **Verify copy** also works with these albums.

## Backing up the collection

Keeps a copy of the whole collection up to date on another drive. You will find it in the **Collection** window.

1. Choose a folder on the other drive. If there is already something else in it, the program suggests the subfolder `Musik-Sicherung`, so that nothing gets mixed up.
2. The program compares and shows what is new, changed or removed.
3. **Back up now** transfers only these files and reads every copy again to verify it.

Nothing is deleted: replaced and removed files go to the folder `Alte Fassungen` in the backup, sorted by date. You can empty it by hand when space runs low. If you only rename files, the program renames the copies too instead of transferring them again.

A cancelled backup continues there next time. If the collection cannot be reached or is empty, nothing happens. If a striking number of files is missing, the program warns you before backing up.

**Automatic backup:** Once you have backed up by hand, the program does it by itself, weekly by default. Under Settings, **Backup**, you choose daily, weekly, monthly, whenever the drive is connected, or off, and the earliest time of day.

- If the drive is not there when a backup is due, it runs as soon as you connect it. If it stays away for long, the program reminds you.
- The program has to be running. If you wish, it starts minimised with Windows.
- Progress and result are shown at the top of the main window. Do not unplug the drive until the backup has finished there.
- If a striking number of files is missing from the collection, it stops and asks you instead of setting them aside in the backup too.
- No backup starts while a CD is being read.

**Verify backup** reads the whole backup and compares it with the checksums in `phonocrate-sicherung.json`. This reveals damage to the disk. It is worth doing after the first backup and then once or twice a year.

## Transferring to a player

Brings a player with its own storage up to date with the collection, for example the Bluesound Vault. You will find it in the **Collection** window.

- Only music and covers are transferred. If a track exists as FLAC and MP3, only FLAC is included, otherwise every album would appear twice in the library.
- Next time, only new and changed files are transferred. What you remove from the collection also disappears from the player. This applies only to files the program put there itself. It never touches other files.
- The program does not keep old versions on the player. That is what the backup is for.

**How to bring the Vault up to date:**

1. Bring the music from the Vault into the collection with **Import old music**.
2. Create the preview for the Vault again. If every album now says “duplicate” and no file is reported as unreadable or unsupported, everything has been imported.
3. Back up the collection and run **Verify backup**.
4. To try it out, transfer to an empty subfolder on the Vault and listen to it.
5. Only then empty the music folder on the Vault in Windows Explorer. The program deliberately does not do this itself.
6. **Transfer to player**, then start “Reindex music collection” in the BluOS app.

You will find the Vault in Explorer under “Network” or by its IP address, for example `\\192.168.1.50`. If Windows asks you to sign in, sign in as Guest. According to the manufacturer, the music is in the folder `Shared` or `Music`.

## Create MP3 from FLAC

Select albums or tracks in the collection and click **Create MP3** at the bottom. The MP3 files are saved with tags and cover next to the FLAC files, which stay unchanged. You set the quality under **Settings**, **Output**. Anything already available as MP3 is skipped. FLAC with a higher resolution than a CD needs ffmpeg for this.

## Music for a stick, memory card, MP3 player or phone

**To stick or phone** copies the selected music, the search result, a playlist or the whole collection.

- **Format:** As MP3 it plays on every device. Existing MP3 files are copied, everything else is converted. Otherwise the files are copied as they are.
- **Next time** the program only copies what is new or changed. It deletes nothing at the destination and leaves files alone that it did not put there. It keeps a record of what it copied there in `phonocrate-export.json`.
- **Android:** If Windows shows no drive letter for the phone, choose a folder on the PC and then drag it to the phone's “Music” folder in Explorer.
- **iPhone and iPod touch:** The easiest way is the free app [VLC](https://apps.apple.com/app/vlc-media-player/id650377962). Copy the music to a folder on the PC here, switch on sharing via Wi-Fi under Network in VLC, open the address it shows in the browser on the PC and drag the files onto the page. Both devices must be on the same Wi-Fi, and VLC has to stay open meanwhile. The music is then in VLC, not in Apple's music app. The steps are also in the window under **iPhone and iPod touch: how it works**. For Apple's music app, add the folder in Apple's program on the PC; iTunes does not support FLAC.

Eject the stick or card in Windows before you remove it. **Transfer to player** is something else: it keeps a device such as the Bluesound Vault in step with the whole collection.

## Listen in the browser

**Listen in the browser** in the collection shows your albums on a phone, tablet or iPod, with covers, search and player. You do not need an app. It is off by default.

- Switch it on in the window and scan the QR code with the camera app. Each code works for one device. Afterwards, save the page as a bookmark.
- The PC must be on and PhonoCrate running, and both must be on the same network. You can remove connected devices at any time. They cannot change or delete anything.
- Whatever the browser cannot play is converted to MP3 during playback, so the first track starts a little later. For formats other than FLAC and MP3 this needs ffmpeg.

## Retagging later

Every album folder contains `cd-info.json` with the MusicBrainz disc ID, the FreeDB ID, the table of contents of the CD and the checksums. The disc ID is also in the tags.

With **Retag** you choose an album folder. The program searches again, also by a changed artist or album. **Write tags** then updates tags, file names, folder and cover. You do not need the CD. Mp3tag can edit the files too. If you rename them there, Retag no longer finds them.

## Settings

All settings are in the **Settings** window. They are saved in `%APPDATA%\PhonoCrate\einstellungen.json`. If there is an `einstellungen.json` next to the EXE, that one is used instead. Click the question mark next to a setting for a short explanation.

**In Explorer:** A right-click on a folder or music files shows the **PhonoCrate** menu with **Play**, **Edit**, **Add to the collection** and **Create MP3**. In Windows 11 it is under “Show more options”. You can turn it off in the settings, and uninstalling removes it.

Placeholders for folders and file names:

| Placeholder | Meaning |
|---|---|
| `{cdnr}` | Finished track number: 01, 02, or 101, 201 with several CDs |
| `{nr}` | Track number without CD number |
| `{titel}`, `{kuenstler}` | Title and artist of the track |
| `{albumkuenstler}`, `{album}` | Artist and name of the album |
| `{jahr}`, `{genre}` | Year, genre |
| `{komponist}` | Composer, otherwise album artist |
| `{sprecher}` | Narrator of an audiobook, otherwise empty |
| `{cd}`, `{cds}` | Number of the CD, number of CDs |
| `{cdordner}` | “CD 1” with several CDs, otherwise empty |
| `{format}` | FLAC or MP3 |

A slash separates folders. For separate folders per format, use for example `{format}/{albumkuenstler}/{album} ({jahr})`.

Under **File names**, **Albums with several CDs**, you choose whether all CDs share one folder or each has its own. In one folder, `{cdnr}` puts the CD number first: 101, 102, 201, 202. With separate folders “CD 1” and “CD 2”, each CD starts at 01. When you switch, the program asks whether to adapt existing albums. Albums with one CD keep 01, 02. `{nr}` is already included in `{cdnr}`. With the **Numbering** switch at the top of the main window you set 01 or 101 by hand, even before inserting the CD. It applies until you change it or close the program.

Bonus DVDs are not counted. If the CD number is missing in the track data, enter it in the main window at “CD … of …”.

## Where the data comes from

- MusicBrainz for track data, Cover Art Archive for covers: turned on, free, no account needed. Wikidata only when you look up a spelling.
- GnuDB, the successor to freedb: asked when MusicBrainz is not certain. The service requires an e-mail address. Enter it under Settings, Track data, otherwise it is skipped.
- Discogs: This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.
- German National Library (Deutsche Nationalbibliothek): only when you look up narrators of audiobooks, no account needed. Author and title are sent.
- AcoustID: only when you click “Recognize by sound”, with your own free key.
- CUETools database for comparing checksums: turned on, no account needed. Only the table of contents of the CD is sent.

The `Datenschutz` folder explains which data is sent (privacy policy, `en.md`).

## Is the copy free of errors?

After reading, the program compares every track with the checksums of other people:

- **Confirmed (n copies):** Others have read exactly the same data. The copy is free of errors.
- **Saved, but uncertain:** The rest of the CD matches other copies, this track does not. Clean the CD and insert it again, then only this track is read again. Outside batch mode it is not ejected by itself.
- **Not confirmed:** The database does not know this pressing. This does not point to an error.

The checksums of your copy are in `cd-info.json` and in the log. To check albums already saved, without the CD: **Retag**, choose the album folder, **Verify copy**. This works with FLAC files only. If a track differs, the album goes to the **To complete** list. The program also reads every finished FLAC file back and compares it with what came from the CD. While it is reading, the PC does not go to sleep by itself.

AccurateRip is not built in, because it requires permission from its operators.

## Keyboard, screen readers and large text

- Everything works without a mouse. The Tab key moves from field to field, the arrow keys help in lists and tabs, the space bar presses buttons and sets check marks.
- Fields, lists and progress bars have names for screen readers such as Windows Narrator or NVDA. Messages are read out as soon as they appear.
- PhonoCrate follows the contrast themes of Windows and the text size from the Windows settings under “Accessibility”. A new text size applies after restarting the program.

Nobody has tried this with a screen reader yet. If you use one, we would be glad to hear from you on GitHub.

## If something does not work

You can select text with the mouse and copy it with Ctrl+C. In lists, on buttons and labels, use the right mouse button. **Copy details** in the main window puts everything about the inserted CD on the clipboard.

- The window stays empty or the program does not start: send `start.log`, `fehler.log` and, if it exists, `haenger.dmp` from `%APPDATA%\PhonoCrate`. The files stay on your PC until you send them.
- A CD is not recognised: click **Read CD** and check the “Drive” field under Settings, Drive.
- Two drives disturb each other or are slow: **Test drives** under Settings, Drive, reads from each one first, then from all at once, and tells you what pays off for you. Nothing is saved. You can copy the report.

## Building it yourself

The source code is on [GitHub](https://github.com/spoa-app/phonocrate). With the .NET 10 SDK:

    dotnet test tests/PhonoCrate.Tests
    dotnet test tests/PhonoCrate.App.Tests
    dotnet publish src/PhonoCrate.App -c Release -r win-x64 -o ausgabe

The tests need ffmpeg.

Libraries used: Avalonia (MIT), Microsoft.Data.Sqlite (MIT), SQLite (public domain), TagLibSharp (LGPL 2.1), libsndfile (LGPL 2.1, contains LAME, mpg123 and FLAC, among others).

## Licence

Copyright © 2026 SPoA.app. Licensed under the EUPL, version 1.2 (`LICENSE.txt`, [versions in all EU languages](https://interoperable-europe.ec.europa.eu/collection/eupl/eupl-text-eupl-12)). The licences of the components used are in the folder `Lizenzen`.

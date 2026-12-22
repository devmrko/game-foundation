package io.github.devmrko.game.studio;

import java.nio.file.*;
import java.util.*;
import java.util.concurrent.TimeUnit;
import java.util.zip.*;
import java.io.*;
import org.springframework.stereotype.Service;

/** Reuses the existing consumer generator; export always pins exact asset bytes. */
@Service
public class ProjectExport {
    private final Documents docs;private final Assets assets;
    ProjectExport(Documents docs,Assets assets){this.docs=docs;this.assets=assets;}
    Path export(String id)throws Exception{
        var project=docs.get(id,"project");
        if(!"story2d".equals(project.get("genre")))throw StudioController.bad("이번 내보내기는 2D 이야기 프로젝트를 지원합니다.");
        String key=UUID.randomUUID().toString();Path root=Path.of("build/studio/exports").toAbsolutePath();Files.createDirectories(root);
        Path destination=root.resolve(key);
        var process=new ProcessBuilder("python3","scripts/new-game.py","--template","adventure2d","--id","studio-"+key,
            "--title",(String)project.get("name"),"--output",destination.toString()).redirectErrorStream(true).redirectOutput(root.resolve(key+".log").toFile()).start();
        if(!process.waitFor(45,TimeUnit.SECONDS)){process.destroyForcibly();throw new IOException("EXPORT_TIMEOUT");}
        if(process.exitValue()!=0)throw new IOException("EXPORT_FAILED");
        Path content=destination.resolve("content");Files.createDirectories(content.resolve("assets"));
        @SuppressWarnings("unchecked") var slots=(Map<String,Object>)project.get("slots");
        var files=new LinkedHashMap<String,String>();var provenance=new ArrayList<Map<String,Object>>();
        for(var slot:slots.entrySet()){
            String assetId=(String)slot.getValue();var asset=docs.get(assetId,"asset");
            String name="assets/"+assetId+".png";Files.write(content.resolve(name),assets.bytes(assetId));files.put(slot.getKey(),name);provenance.add(asset);
        }
        @SuppressWarnings("unchecked") var story=(Map<String,Object>)project.get("story");
        var manifest=Map.of("id",id,"title",project.get("name"),"revision",project.get("revision"),"story",StudioController.narrativeStory(story),"images",files);
        Files.writeString(content.resolve("studio.json"),docs.encode(manifest));
        Files.writeString(content.resolve("asset-provenance.json"),docs.encode(provenance));
        Files.writeString(destination.resolve("main.gd"),"extends GFStudioRuntime\n\nfunc _ready() -> void:\n\tsuper._ready()\n\tload_manifest_file(\"res://content/studio.json\")\n");
        Files.writeString(destination.resolve("README.md"),"# "+project.get("name")+"\n\nGodot 4.7.2에서 project.godot을 열고 실행하세요.\n\n정적 2D 이야기 키트입니다. 캐릭터 애니메이션·자유 이동은 포함하지 않습니다.\n\ncontent/studio.json에 적용 버전을 고정하고 content/assets에 실제 PNG를 포함했습니다. content/asset-provenance.json에서 출처와 생성 설명을 확인할 수 있습니다. 생성 서비스 키나 서버 연결은 실행에 필요하지 않습니다.\n");
        Path archive=root.resolve(key+".zip");
        try(var zip=new ZipOutputStream(Files.newOutputStream(archive));var walk=Files.walk(destination)){
            for(Path source:walk.filter(Files::isRegularFile).toList()){
                zip.putNextEntry(new ZipEntry(destination.relativize(source).toString().replace('\\','/')));Files.copy(source,zip);zip.closeEntry();
            }
        }
        return archive;
    }
}
